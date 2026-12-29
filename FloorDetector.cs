using System;
using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using Dalamud.Plugin.Services;
using Reloaded.Hooks;

namespace TreasureHunter;

/// <summary>
/// 层号检测器 — Hook RaptureLogModule.ShowLogMessageUInt
/// 当 logMessageId 为宝物库换门消息时，value 参数即为层号。
/// 只读 detour，不修改任何内存。异常看门狗自动卸载。
/// </summary>
public unsafe class FloorDetector : IDisposable
{
    // ShowLogMessageUInt(uint logMessageId, uint value)
    // 多个候选签名（国际服/国服版本差异）
    private static readonly string[] ShowLogMessageUIntSigs = new[]
    {
        "E9 ?? ?? ?? ?? 0C ?? 88 42",       // 国际服 API15
        "E8 ?? ?? ?? ?? 0C ?? 88 42",       // jmp→call 变体
        "E8 ?? ?? ?? ?? C6 43 34 03",       // ShowLogMessageTextParameters 附近
    };

    // 宝物库换门日志 ID（"打开了通往第{n}区的大门！"）
    private const uint LogIdDoorGate = 6998;
    // 备选日志 ID（部分版本/语言可能使用）
    private const uint LogIdDoorGateAlt = 9365;

    [UnmanagedFunctionPointer(CallingConvention.ThisCall)]
    private delegate void ShowLogMessageUIntDelegate(IntPtr thisPtr, uint logMessageId, uint value);

    private readonly IPluginLog _log;
    private readonly ISigScanner _sigScanner;
    private Hook<ShowLogMessageUIntDelegate>? _hook;
    private int _faults;

    /// <summary>最新检测到的层号（0=未检测到）</summary>
    public int CurrentFloor { get; private set; }

    /// <summary>层号变化事件（新层号）</summary>
    public event Action<int>? OnFloorChanged;

    /// <summary>原始日志落盘（调试用）</summary>
    private readonly ConcurrentQueue<(DateTime t, uint id, uint val)> _queue = new();
    private readonly string _probePath;

    public string Status { get; private set; } = "未启用";

    public FloorDetector(ISigScanner sigScanner, IPluginLog log, string configDir)
    {
        _sigScanner = sigScanner;
        _log = log;
        _probePath = System.IO.Path.Combine(configDir, "floor_hook_probe.jsonl");
    }

    public void Enable()
    {
        if (_hook != null) return;
        foreach (var sig in ShowLogMessageUIntSigs)
        {
            try
            {
                var addr = _sigScanner.ScanText(sig);
                if (addr == IntPtr.Zero) continue;

                _hook = new Hook<ShowLogMessageUIntDelegate>(Detour, (nuint)addr);
                _hook.Activate();
                Status = $"已挂载 @ 0x{addr:X} (sig={sig})";
                _log.Info($"FloorDetector: ShowLogMessageUInt hook @ 0x{addr:X} sig={sig}");
                return;
            }
            catch (Exception ex)
            {
                _log.Debug($"FloorDetector: 签名 {sig} 尝试失败: {ex.Message}");
                _hook = null;
            }
        }
        Status = "所有签名均未解析（聊天日志 fallback 仍可用）";
        _log.Warning("FloorDetector: 所有 ShowLogMessageUInt 签名均未找到，层号检测依赖聊天日志");
    }

    public void Disable()
    {
        var hook = _hook;
        _hook = null;
        try { hook?.Disable(); } catch { }
        Status = "已停用";
    }

    private void Detour(IntPtr thisPtr, uint logMessageId, uint value)
    {
        var original = _hook?.OriginalFunction;
        try
        {
            if (_faults == 0)
            {
                // 落盘所有 ShowLogMessageUInt 调用（探针阶段，后续可移除）
                if (_queue.Count >= 1024) _queue.TryDequeue(out _);
                _queue.Enqueue((DateTime.Now, logMessageId, value));

                // 检测换门消息
                if (logMessageId == LogIdDoorGate || logMessageId == LogIdDoorGateAlt)
                {
                    var floor = (int)value;
                    if (floor > 0 && floor != CurrentFloor)
                    {
                        CurrentFloor = floor;
                        OnFloorChanged?.Invoke(floor);
                        _log.Info($"[FloorDetector] 层号变更 → L{floor} (logId={logMessageId})");
                    }
                }
            }
        }
        catch
        {
            _faults++;
            Disable(); // 看门狗
        }
        if (original != null)
            original(thisPtr, logMessageId, value);
    }

    /// <summary>主线程消费：探针落盘</summary>
    public void Tick()
    {
        if (_queue.IsEmpty) return;
        var sb = new System.Text.StringBuilder();
        while (_queue.TryDequeue(out var e))
            sb.AppendLine(Newtonsoft.Json.JsonConvert.SerializeObject(new
            {
                t = e.t.ToString("HH:mm:ss.fff"),
                logId = e.id,
                value = e.val,
            }));
        if (sb.Length == 0) return;
        try { System.IO.File.AppendAllText(_probePath, sb.ToString()); }
        catch { }
    }

    /// <summary>重置层号（进新副本时调用）</summary>
    public void Reset() => CurrentFloor = 0;

    public void Dispose() => Disable();
}
