using System;
using System.Collections.Concurrent;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Network;
using Reloaded.Hooks;
using Newtonsoft.Json;
using Reloaded.Hooks.Definitions;

namespace TreasureHunter;

/// <summary>
/// 包级只读观察器（安全优先）
/// - 仅 detour 读取 ActorControl，绝不修改/发送任何包或内存
/// - 默认关闭 + 显式知情同意 + 游戏版本闸门（版本变化自动停用）
/// - 异常看门狗：任何异常立即卸载钩子
/// - 有界队列 + 主线程消费；原始数据落盘仅供校准，不直接改写统计（保证正确性由聊天/对象表共识负责）
/// </summary>
public unsafe class PacketObserver : IDisposable
{
    private delegate void ActorControlDelegate(uint a1, uint a2, uint a3, uint a4, uint a5, uint a6, uint a7, uint a8, uint a9, uint a10, ulong a11, byte a12);

    private readonly Configuration _cfg;
    private readonly IPluginLog _log;
    private readonly string _capturePath;
    private IHook<ActorControlDelegate>? _hook;
    private readonly ConcurrentQueue<(DateTime t, uint a1, uint a2, uint a3, uint a4, uint a5, uint a6, uint a7)> _queue = new();
    private const int QueueCap = 4096;
    private int _faults;

    public string Status { get; private set; } = "未启用";
    public long Captured { get; private set; }

    public PacketObserver(Configuration cfg, IPluginLog log, string configDir)
    {
        _cfg = cfg;
        _log = log;
        _capturePath = Path.Combine(configDir, "packet_capture.jsonl");
        _floorProbePath = Path.Combine(configDir, "floor_probe.jsonl");
    }

    /// <summary>启用（需知情同意+版本闸门）</summary>
    public void Enable()
    {
        if (_hook != null) return;
        if (!_cfg.PacketObserveConsent) { Status = "需先勾选知情同意"; return; }
        try
        {
            var ver = FFXIVClientStructs.FFXIV.Client.System.Framework.Framework.Instance()->GameVersionString.ToString();
            if (string.IsNullOrEmpty(_cfg.PacketGateVersion)) _cfg.PacketGateVersion = ver;
            else if (_cfg.PacketGateVersion != ver)
            {
                _cfg.PacketObserveEnabled = false;
                Status = "游戏版本变化，已自动停用（需重新同意）";
                _cfg.PacketObserveConsent = false;
                return;
            }

            var addr = PacketDispatcher.Addresses.HandleActorControlPacket.Value;
            if (addr == IntPtr.Zero) { Status = "签名未解析，拒绝启用"; return; }

            _hook = new Hook<ActorControlDelegate>(Detour, (nuint)addr);
            _hook.Activate();
            Status = $"只读钩子已挂载（版本 {ver}）";
        }
        catch (Exception ex)
        {
            _hook = null;
            _cfg.PacketObserveEnabled = false;
            Status = "挂载失败已停用: " + ex.Message;
            _log.Warning($"PacketObserver 挂载失败: {ex}");
        }
    }

    public void Disable()
    {
        var hook = _hook;
        _hook = null;
        try { hook?.Disable(); } catch { }
        Status = "已停用";
    }

    private void Detour(uint a1, uint a2, uint a3, uint a4, uint a5, uint a6, uint a7, uint a8, uint a9, uint a10, ulong a11, byte a12)
    {
        // 只读：先缓存原函数委托再记录；热路径仅入队原始值，不做序列化/分配字符串。
        // 任何清理路径（看门狗/Dispose）都不影响放行原函数。
        var original = _hook?.OriginalFunction;
        try
        {
            if (_cfg.PacketObserveEnabled && _faults == 0)
            {
                if (_queue.Count >= QueueCap) _queue.TryDequeue(out _);
                _queue.Enqueue((DateTime.Now, a1, a2, a3, a4, a5, a6, a7));
                Captured++;
            }
        }
        catch
        {
            _faults++;
            Disable(); // 看门狗：异常立即卸载
        }
        if (original != null)
            original(a1, a2, a3, a4, a5, a6, a7, a8, a9, a10, a11, a12);
    }

    // FloorProbe: 0x8009 (TreasureHunt DirectorUpdate) 单独落盘路径
    private readonly string _floorProbePath;

    /// <summary>主线程消费：原始落盘（校准用），不改写统计</summary>
    public void Tick()
    {
        if (_cfg.PacketObserveEnabled && _hook == null && _faults == 0) Enable();

        var sbRaw = new StringBuilder();
        var sbFloor = new StringBuilder();

        while (_queue.TryDequeue(out var e))
        {
            // 0x8009 = DirectorUpdateCategory.TreasureHunt → 始终落盘到 floor_probe.jsonl
            if (e.a1 == 0x8009)
            {
                sbFloor.AppendLine(JsonConvert.SerializeObject(new
                {
                    t = e.t.ToString("HH:mm:ss.fff"),
                    cat = e.a1, id = e.a2, r = e.a3, p3 = e.a4, p4 = e.a5, p5 = e.a6, p6 = e.a7,
                }));
            }

            // 全量落盘（需 PacketRawCapture 开启）
            if (_cfg.PacketRawCapture)
            {
                sbRaw.AppendLine(JsonConvert.SerializeObject(new
                {
                    t = e.t.ToString("HH:mm:ss.fff"),
                    cat = e.a1, id = e.a2, r = e.a3, p3 = e.a4, p4 = e.a5, p5 = e.a6, p6 = e.a7,
                }));
            }
        }

        // 0x8009 始终写入
        if (sbFloor.Length > 0)
        {
            try { File.AppendAllText(_floorProbePath, sbFloor.ToString()); }
            catch (Exception ex) { _log.Debug($"floor_probe 落盘失败: {ex.Message}"); }
        }

        // 全量包仅在 RawCapture 开启时写入
        if (sbRaw.Length > 0)
        {
            try { File.AppendAllText(_capturePath, sbRaw.ToString()); }
            catch (Exception ex) { _log.Debug($"包落盘失败: {ex.Message}"); }
        }
    }

    public void Dispose() => Disable();
}
