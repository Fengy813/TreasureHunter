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
/// 通道① 托管API差集（辅助/兜底）
///   每帧对比 IObjectTable 前后快照，新增=spawn，等价于直接感知刷新。
///
/// 通道② 函数Hook —— 主采信源（最接近 ACT AddCombatant）
///   ISigScanner 定位 + Reloaded.Hooks 只读 detour，事件瞬间拿到 ObjectID，
///   需要维护特征值（版本更新时可能会变），只读不改内存。
///
/// 通道③ 网络包 NpcSpawn（预留接口：opcode 语义校准后由包观察侧接线；当前未接入）
///
/// 仲裁：②命中即采信；②不可用时①兜底避免漏记；①/③差异仅提醒不丢数据。
/// </summary>
public class MonsterDetector : IDisposable
{
    // ── 通道① 托管API差集 ──────────────────────────────────────────
    private Dictionary<ulong, DetectedNpc> _prevObjects = new();
    private Dictionary<ulong, DetectedNpc> _currentObjects = new();
    private readonly IObjectTable _objects;

    // ── 通道② 函数Hook ──────────────────────────────────────────────
    private readonly ISigScanner _sigScanner;
    private readonly IPluginLog _log;
    private Hook<AddCombatantDelegate>? _addCombatantHook;
    private volatile bool _hookEnabled;

    // 特征值：定位 ffxiv_dx11.exe 中 AddCombatant 相关函数
    // 失效则自动回退到通道①兜底
    private const string AddCombatantSignature = "48 89 5C 24 ?? 48 89 6C 24 ?? 48 89 74 24 ?? 57 48 83 EC 30 49 8B F8 8B F2";

    [UnmanagedFunctionPointer(CallingConvention.ThisCall)]
    private delegate void AddCombatantDelegate(IntPtr thisPtr, uint objectId, IntPtr spawnData, uint flags);

    // ── 事件产出 ────────────────────────────────────────────────────
    private readonly ConcurrentQueue<DetectedNpc> _spawnQueue = new();
    private const int QueueCap = 256;

    /// <summary>本轮采信产出（②优先；②不可用时①兜底）</summary>
    public IReadOnlyList<DetectedNpc> ConsensusSpawns => _accepted;
    private readonly List<DetectedNpc> _accepted = new();
    private readonly HashSet<ulong> _hookSeen = new();
    private readonly Queue<(ulong id, DateTime at)> _recentHookIds = new();
    private readonly Dictionary<ulong, DetectedNpc> _deferred = new();
    private readonly List<string> _warnings = new();
    private static readonly TimeSpan CrossWindow = TimeSpan.FromSeconds(2);

    // ── 统计 ────────────────────────────────────────────────────────
    public string Status { get; private set; } = "未启用";
    public string HookStatus { get; private set; } = "未标定";
    public bool HookActive => _hookEnabled && _addCombatantHook != null;
    public long DetectionsChannel1 { get; private set; }
    public long DetectionsChannel2 { get; private set; }
    public long DetectionsChannel3 { get; private set; }
    public int ConsensusCount => _accepted.Count;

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
        _log = log;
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
        // 通道③：预留 OnNetworkNpcSpawn 接口，待包级 NpcSpawn opcode 校准后接线
    }

    public void Disable()
    {
        DisableHook();
        Status = "已停用";
        HookStatus = "已卸载";
        _accepted.Clear();
        _hookSeen.Clear();
        _recentHookIds.Clear();
        _deferred.Clear();
        _warnings.Clear();
    }

    /// <summary>
    /// 主线程每帧调用。
    /// 通道①：对比 IObjectTable 前后快照，产出 spawn/despawn 事件。
    /// 消费队列中三通道事件：②为主采信，①/③差异仅提醒。
    /// </summary>
    public void Tick()
    {
        // 通道①：快照差集
        DetectFromManagedApi();

        // 消费 spawn 队列做交叉验证
        FlushAndCrossValidate();
    }

    /// <summary>取走本轮采信的怪物列表并清空</summary>
    public List<DetectedNpc> DrainConsensus()
    {
        var result = new List<DetectedNpc>(_accepted);
        _accepted.Clear();
        return result;
    }

    /// <summary>取走本轮通道差异提醒（不影响记录）</summary>
    public List<string> DrainWarnings()
    {
        var result = new List<string>(_warnings);
        _warnings.Clear();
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
        _currentObjects = cur;

        // 新出现 = spawn
        foreach (var kv in cur)
        {
            if (!_prevObjects.ContainsKey(kv.Key))
            {
                _spawnQueue.Enqueue(kv.Value);
                DetectionsChannel1++;
            }
        }
        // 消失 = despawn（仅校准语义，不入 spawn 队列）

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
                HookStatus = "当前版本未标定（无有效签名），采集由物体表承担";
                _log.Info("MonsterDetector: AddCombatant 签名未标定，怪物采集由物体表差集承担（无影响）");
                return;
            }

            _addCombatantHook = new Hook<AddCombatantDelegate>(OnAddCombatant, (nuint)addr);
            _addCombatantHook.Activate();
            _hookEnabled = true;
            HookStatus = $"已挂载 @ 0x{addr:X}";
            _log.Info($"MonsterDetector: AddCombatant hook 已挂载 @ 0x{addr:X}");
        }
        catch (Exception ex)
        {
            _addCombatantHook = null;
            _hookEnabled = false;
            HookStatus = "当前版本未标定（Hook不可用），采集由物体表承担";
            _log.Info($"MonsterDetector: AddCombatant hook 不可用（{ex.Message}），怪物采集由物体表差集承担");
        }
    }

    private void DisableHook()
    {
        _hookEnabled = false;
        var hook = _addCombatantHook;
        _addCombatantHook = null;
        try { hook?.Disable(); } catch { }
    }

    private void OnAddCombatant(IntPtr thisPtr, uint objectId, IntPtr spawnData, uint flags)
    {
        // 只读：只记录，不改内存。先缓存原函数委托，任何清理路径都不影响放行。
        var original = _addCombatantHook?.OriginalFunction;
        try
        {
            if (_hookEnabled)
            {
                lock (_hookSeen)
                {
                    _hookSeen.Add(objectId);
                    _recentHookIds.Enqueue((objectId, DateTime.Now));
                    while (_recentHookIds.Count > 512) _recentHookIds.Dequeue();
                }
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
        if (original != null)
            original(thisPtr, objectId, spawnData, flags);
    }

    // ════════════════════════════════════════════════════════════════
    // 通道③：网络包（NpcSpawn OP 码）
    // ════════════════════════════════════════════════════════════════

    /// <summary>
    /// 预留接口：包级 NpcSpawn opcode 校准后由包观察侧调用。
    /// 网络包可能早于物体表入表；名称在 Tick 时补全。
    /// 当前无调用方（ActorControl 观察不含 NpcSpawn），不参与仲裁。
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
    // 主采信仲裁（②优先，①兜底，③单独出现仅提醒）
    // ════════════════════════════════════════════════════════════════

    private void FlushAndCrossValidate()
    {
        // 上一轮②命中但物体表尚未入表的，先重试补全
        foreach (var kv in _deferred.ToList())
        {
            Enrich(kv.Value);
            if (!string.IsNullOrEmpty(kv.Value.Name))
            {
                _accepted.Add(kv.Value);
                _deferred.Remove(kv.Key);
            }
            else if ((DateTime.Now - kv.Value.DetectedAt).TotalSeconds > 5)
            {
                Warn($"②命中 {kv.Key:X8} 但5秒内无法补全名称，放弃");
                _deferred.Remove(kv.Key);
            }
        }

        // 消费队列并按 ObjectID 分组
        var byId = new Dictionary<ulong, List<DetectedNpc>>();
        while (_spawnQueue.TryDequeue(out var npc))
        {
            if (!byId.TryGetValue(npc.ObjectId, out var list))
                list = byId[npc.ObjectId] = new List<DetectedNpc>();
            list.Add(npc);
        }

        var now = DateTime.Now;
        lock (_hookSeen)
        {
            while (_recentHookIds.Count > 0 && now - _recentHookIds.Peek().at > CrossWindow)
                _recentHookIds.Dequeue();
        }

        // 对每个 ObjectID：②命中即采信；否则①兜底；③单独出现只提醒
        foreach (var kv in byId)
        {
            var detections = kv.Value;
            var ch1 = detections.Any(d => d.Source == "managed_diff");
            var ch2 = detections.Any(d => d.Source == "hook_addcombatant");
            var ch3 = detections.Any(d => d.Source == "packet_npcspawn");
            bool hookRecent;
            lock (_hookSeen) hookRecent = _hookSeen.Contains(kv.Key) || _recentHookIds.Any(x => x.id == kv.Key);
            ch2 |= hookRecent;

            var primary = detections.Find(d => d.Source == "hook_addcombatant")
                       ?? detections.Find(d => d.Source == "managed_diff")
                       ?? detections[0];
            Enrich(primary);
            primary.ConsensusVotes = (ch1 ? 1 : 0) + (ch2 ? 1 : 0) + (ch3 ? 1 : 0);
            primary.Channel1 = ch1;
            primary.Channel2 = ch2;
            primary.Channel3 = ch3;

            if (ch2)
            {
                primary.Source = "hook_addcombatant";
                primary.Consensus = true;
                if (string.IsNullOrEmpty(primary.Name))
                {
                    primary.DetectedAt = now;
                    _deferred[kv.Key] = primary;
                }
                else
                {
                    _accepted.Add(primary);
                    if (!ch1) Warn($"②已采信 {primary.Name}({kv.Key:X8})，①物体表暂未见（仅提醒）");
                }
            }
            else if (ch1)
            {
                primary.Source = "managed_diff";
                primary.Consensus = true;
                _accepted.Add(primary);
                if (HookActive) Warn($"②未见 {primary.Name}({kv.Key:X8})，暂用①记录（仅提醒）");
            }
            else if (ch3)
            {
                Warn($"③见到 {kv.Key:X8} 但②/①未确认，仅校准不记录");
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
                        votes = primary.ConsensusVotes,
                        consensus = primary.Consensus,
                    }) + "\n");
                }
                catch { }
            }
        }
    }

    private void Enrich(DetectedNpc npc)
    {
        if (!string.IsNullOrEmpty(npc.Name)) return;
        if (_currentObjects.TryGetValue(npc.ObjectId, out var cur) && cur != null)
        {
            npc.Name = cur.Name;
            npc.Kind = cur.Kind;
            npc.OwnerId = cur.OwnerId;
            return;
        }
        // fallback: iterate object table
        foreach (var obj in _objects)
        {
            if (obj == null || obj.GameObjectId != npc.ObjectId) continue;
            npc.Name = obj.Name?.TextValue ?? "";
            npc.Kind = (byte)obj.ObjectKind;
            npc.OwnerId = obj.OwnerId;
            return;
        }
    }

    private void Warn(string msg)
    {
        if (_warnings.Count < 32) _warnings.Add(msg);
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
    public DateTime DetectedAt = DateTime.Now;

    // 交叉验证结果
    public bool Consensus;
    public int ConsensusVotes;
    public bool Channel1;
    public bool Channel2;
    public bool Channel3;
}
