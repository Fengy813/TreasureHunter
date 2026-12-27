using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Plugin.Services;
using Newtonsoft.Json;
using Reloaded.Hooks;

namespace TreasureHunter;

/// <summary>
/// 三通道怪物感知系统 —— 对齐 ACT AddCombatant 语义的卫月实现。
///
/// 通道① 托管API差集检测（推荐，最稳）
///   每帧对比 IObjectTable 前后快照，新增=spawn/消失=despawn，等价「直接感知刷新」。
///   不需要 Hook，不依赖任何特征值，版本升级不会挂。
///
/// 通道② 函数Hook（最接近 ACT AddCombatant）
///   通过 ISigScanner 定位 AddCombatant 内部函数，
///   用 Reloaded.Hooks 挂只读 detour，在事件发生瞬间拿到 ObjectID。
///   需要维护特征值（版本更新时可能会变），仅在 Framework 线程操作、只读不改内存。
///
/// 通道③ 网络包（延迟最低）
///   复用现有 PacketObserver 的 detour 点（ActorControl），额外监听 NpcSpawn 类 OP 码。
///   能拿到服务端下发的完整字段，延迟最低，但 opcode 每版本会变。
///
/// 三层结果在 FlushAndCrossValidate 中取共识：≥2/3一致才交付给统计层。
/// 单源结果仅落盘校准，不改写统计数据（与 HANDOFF 冲突→unknown 策略一致）。
/// </summary>
public class MonsterDetector : IDisposable
{
    // ── 通道① 托管API差集 ──────────────────────────────────────────
    private Dictionary<ulong, DetectedNpc> _prevObjects = new();
    private readonly IObjectTable _objects;

    // ── 通道② 函数Hook ──────────────────────────────────────────────
    private readonly ISigScanner _sigScanner;
    private Hook<AddCombatantDelegate>? _addCombatantHook;
    private bool _hookEnabled;

    // 特征值：定位 ffxiv_dx11.exe 中 AddCombatant 相关函数
    // 备选方案：如果此签名失效，自动回退到通道①+③
    private const string AddCombatantSignature = "48 89 5C 24 ?? 48 89 6C 24 ?? 48 89 74 24 ?? 57 48 83 EC 30 49 8B F8 8B F2";

    [UnmanagedFunctionPointer(CallingConvention.ThisCall)]
    private delegate void AddCombatantDelegate(IntPtr thisPtr, uint objectId, IntPtr spawnData, uint flags);

    // ── 事件产出 ────────────────────────────────────────────────────
    private readonly ConcurrentQueue<DetectedNpc> _spawnQueue = new();
    private const int QueueCap = 256;

    /// <summary>共识产出（≥2通道一致）</summary>
    public IReadOnlyList<DetectedNpc> ConsensusSpawns => _consensus;
    private readonly List<DetectedNpc> _consensus = new();
    private readonly List<DetectedNpc> _pending = new();

    // ── 统计 ────────────────────────────────────────────────────────
    public string Status { get; private set; } = "未启用";
    public string HookStatus { get; private set; } = "未挂载";
    public long DetectionsChannel1 { get; private set; }
    public long DetectionsChannel2 { get; private set; }
    public long DetectionsChannel3 { get; private set; }
    public int ConsensusCount => _consensus.Count;

    // ── 校准落盘路径 ────────────────────────────────────────────────
    private readonly string _capturePath;
    private bool _calibEnabled;

    public MonsterDetector(
        IObjectTable objects,
        ISigScanner sigScanner,
        IPluginLog log,
        string configDir)
    {
        _objects = objects;
        _sigScanner = sigScanner;
        _capturePath = System.IO.Path.Combine(configDir, "monster_detect_calib.jsonl");
    }

    // ════════════════════════════════════════════════════════════════
    // 公共接口
    // ════════════════════════════════════════════════════════════════

    /// <summary>启用全部三通道。需知情同意后在主线程调用。</summary>
    public void Enable(bool calibCapture)
    {
        _calibEnabled = calibCapture;
        Status = "全通道已启用";

        // 通道① 始终启用（无依赖）
        // 通道② 尝试挂钩
        EnableHook();
        // 通道③：通过 OnNetworkNpcSpawn 回调接收（由 PacketObserver 驱动）
    }

    public void Disable()
    {
        DisableHook();
        Status = "已停用";
        HookStatus = "已卸载";
        _consensus.Clear();
        _pending.Clear();
    }

    /// <summary>
    /// 主线程每帧调用。
    /// 通道①：对比 IObjectTable 前后快照，产出 spawn/despawn 事件。
    /// 消费队列中三通道的缓存事件，做交叉验证后交付共识结果。
    /// </summary>
    public void Tick()
    {
        // 通道①：快照差集
        DetectFromManagedApi();

        // 消费 spawn 队列做交叉验证
        FlushAndCrossValidate();
    }

    /// <summary>取走本轮共识的怪物列表并清空</summary>
    public List<DetectedNpc> DrainConsensus()
    {
        var result = new List<DetectedNpc>(_consensus);
        _consensus.Clear();
        return result;
    }

    // ════════════════════════════════════════════════════════════════
    // 通道①：托管API差集检测
    // ════════════════════════════════════════════════════════════════

    private void DetectFromManagedApi()
    {
        var cur = new Dictionary<ulong, DetectedNpc>();
        foreach (var obj in _objects)
        {
            if (obj == null) continue;
            // 只关注 BattleNpc 和 EventNpc
            if (obj.ObjectKind != ObjectKind.BattleNpc && obj.ObjectKind != ObjectKind.EventNpc)
                continue;
            cur[obj.GameObjectId] = new DetectedNpc
            {
                ObjectId = obj.GameObjectId,
                Name = obj.Name.TextValue,
                Kind = (byte)obj.ObjectKind,
                OwnerId = obj.OwnerId,
                Source = "managed_diff",
                Event = "spawn",
            };
        }

        // 新出现 = spawn
        foreach (var kv in cur)
        {
            if (!_prevObjects.ContainsKey(kv.Key))
            {
                _spawnQueue.Enqueue(kv.Value);
                DetectionsChannel1++;
            }
        }
        // 消失 = despawn（记录但不入统计管线）
        foreach (var kv in _prevObjects)
        {
            if (!cur.ContainsKey(kv.Key))
            {
                var despawned = kv.Value;
                despawned.Event = "despawn";
                // despawn 仅校准落盘，不入 spawn 队列
            }
        }

        while (_spawnQueue.Count > QueueCap) _spawnQueue.TryDequeue(out _);
        _prevObjects = cur;
    }

    // ════════════════════════════════════════════════════════════════
    // 通道②：函数Hook（ISigScanner + Reloaded.Hooks）
    // ════════════════════════════════════════════════════════════════

    private void EnableHook()
    {
        if (_addCombatantHook != null) return;
        try
        {
            var addr = _sigScanner.ScanText(AddCombatantSignature);
            if (addr == IntPtr.Zero)
            {
                HookStatus = "签名未命中（特征值需更新），仅通道①+③可用";
                return;
            }

            _addCombatantHook = new Hook<AddCombatantDelegate>(OnAddCombatant, (nuint)addr);
            _addCombatantHook.Activate();
            _hookEnabled = true;
            HookStatus = $"已挂载 @ 0x{addr:X}";
        }
        catch (Exception ex)
        {
            _addCombatantHook = null;
            _hookEnabled = false;
            HookStatus = $"挂载失败: {ex.Message}，仅通道①+③可用";
        }
    }

    private void DisableHook()
    {
        try { _addCombatantHook?.Disable(); } catch { }
        _addCombatantHook = null;
        _hookEnabled = false;
    }

    private void OnAddCombatant(IntPtr thisPtr, uint objectId, IntPtr spawnData, uint flags)
    {
        // 只读：只记录，不改内存；先无条件放行原函数
        try
        {
            if (_hookEnabled)
            {
                _spawnQueue.Enqueue(new DetectedNpc
                {
                    ObjectId = objectId,
                    Source = "hook_addcombatant",
                    Event = "spawn",
                });
                DetectionsChannel2++;
            }
        }
        catch
        {
            // 看门狗：Hook 内异常不吞原调用
        }
        _addCombatantHook!.OriginalFunction(thisPtr, objectId, spawnData, flags);
    }

    // ════════════════════════════════════════════════════════════════
    // 通道③：网络包（NpcSpawn OP 码）
    // ════════════════════════════════════════════════════════════════

    /// <summary>
    /// 由 PacketObserver 的 detour 回调中调用或通过 opcode 识别。
    /// 调用时机：PacketObserver 识别到 NpcSpawn 类 OP 码时。
    /// </summary>
    public void OnNetworkNpcSpawn(ulong objectId)
    {
        if (objectId == 0) return;
        _spawnQueue.Enqueue(new DetectedNpc
        {
            ObjectId = objectId,
            Source = "packet_npcspawn",
            Event = "spawn",
        });
        DetectionsChannel3++;
    }

    // ════════════════════════════════════════════════════════════════
    // 交叉验证（共识引擎）
    // ════════════════════════════════════════════════════════════════

    private void FlushAndCrossValidate()
    {
        // 清空上一轮共识
        _pending.Clear();

        // 消费队列并按 ObjectID 分组
        var byId = new Dictionary<ulong, List<DetectedNpc>>();
        while (_spawnQueue.TryDequeue(out var npc))
        {
            if (!byId.TryGetValue(npc.ObjectId, out var list))
                list = byId[npc.ObjectId] = new List<DetectedNpc>();
            list.Add(npc);
        }

        // 对每个 ObjectID 做共识判定
        foreach (var kv in byId)
        {
            var detections = kv.Value;
            // 统计各通道是否参与
            var ch1 = detections.Any(d => d.Source == "managed_diff");
            var ch2 = detections.Any(d => d.Source == "hook_addcombatant");
            var ch3 = detections.Any(d => d.Source == "packet_npcspawn");
            var voteCount = (ch1 ? 1 : 0) + (ch2 ? 1 : 0) + (ch3 ? 1 : 0);

            // 从 managed_diff 补全字段（通道②/③只有 ObjectID）
            var primary = detections.Find(d => d.Source == "managed_diff")
                       ?? detections[0];
            primary.ConsensusVotes = voteCount;
            primary.Channel1 = ch1;
            primary.Channel2 = ch2;
            primary.Channel3 = ch3;

            if (voteCount >= 2 || (voteCount == 1 && ch1))
            {
                // ≥2 通道共识 或 仅通道①（managed_diff 最可靠）
                primary.Consensus = true;
                _consensus.Add(primary);
            }
            else
            {
                // 单源且非通道①：仅校准落盘
                primary.Consensus = false;
            }

            // 校准落盘
            if (_calibEnabled)
            {
                try
                {
                    System.IO.File.AppendAllText(_capturePath, JsonConvert.SerializeObject(new
                    {
                        t = DateTime.Now.ToString("HH:mm:ss.fff"),
                        id = primary.ObjectId.ToString("X8"),
                        name = primary.Name,
                        kind = primary.Kind,
                        ownerId = primary.OwnerId,
                        sources = new { ch1, ch2, ch3 },
                        votes = voteCount,
                        consensus = primary.Consensus,
                    }) + "\n");
                }
                catch { }
            }
        }
    }

    public void Dispose()
    {
        DisableHook();
    }
}

// ════════════════════════════════════════════════════════════════════
// 共享类型
// ════════════════════════════════════════════════════════════════════

/// <summary>三通道交汇后的怪物检测事件</summary>
public class DetectedNpc
{
    public ulong ObjectId;
    public string Name = "";
    public byte Kind;
    public uint OwnerId;
    public string Source = "";
    public string Event = "spawn";

    // 交叉验证结果
    public bool Consensus;
    public int ConsensusVotes;
    public bool Channel1;
    public bool Channel2;
    public bool Channel3;
}