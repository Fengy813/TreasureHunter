using System;
using System.Reflection;
using System.Runtime.InteropServices;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Network;

namespace TreasureHunter;

/// <summary>
/// 宝藏库实时预测：Hook PacketDispatcher.OnReceivePacket（虚函数表第 1 项），
/// 解析转盘召唤与开门结果网络包，在结果公布前/同时识别。
/// 包体偏移与特征值基于宝藏库网络包协议分析，独立实现。
/// </summary>
public unsafe class TreasurePredictor : IDisposable
{
    [UnmanagedFunctionPointer(CallingConvention.ThisCall)]
    private delegate void OnReceivePacketDelegate(nint dispatcher, uint targetId, nint packetPtr);

    private readonly IGameInteropProvider _interop;
    private readonly IPluginLog _log;
    private Dalamud.Hooking.Hook<OnReceivePacketDelegate>? _hook;

    /// <summary>转盘召唤结果（mapName + 召唤类型中文）</summary>
    public event Action<string, string>? OnWheel;
    /// <summary>开门结果（第 N 轮 + 是否成功）</summary>
    public event Action<uint, bool>? OnGate;

    public string Status { get; private set; } = "未初始化";

    public TreasurePredictor(IGameInteropProvider interop, IPluginLog log)
    {
        _interop = interop;
        _log = log;
        Initialize();
    }

    private void Initialize()
    {
        try
        {
            var addr = ResolveOnReceivePacketAddress();
            if (addr == nint.Zero)
            {
                Status = "OnReceivePacket 地址解析失败（转盘/开门预测不可用）";
                _log.Info($"TreasurePredictor: {Status}");
                return;
            }

            _hook = _interop.HookFromAddress<OnReceivePacketDelegate>(addr, OnReceivePacket);
            _hook.Enable();
            Status = $"已挂载 @ 0x{addr:X}";
            _log.Info($"TreasurePredictor: {Status}");
        }
        catch (Exception ex)
        {
            _hook = null;
            Status = $"挂载失败: {ex.Message}";
            _log.Info($"TreasurePredictor: {Status}");
        }
    }

    private static nint ResolveOnReceivePacketAddress()
    {
        try
        {
            var addresses = typeof(PacketDispatcher).GetNestedType("Addresses", BindingFlags.Public | BindingFlags.Static);
            var field = addresses?.GetField("StaticVirtualTable", BindingFlags.Public | BindingFlags.Static)
                     ?? addresses?.GetField("VirtualTable", BindingFlags.Public | BindingFlags.Static);
            var vtable = Unwrap(field?.GetValue(null));
            if (vtable == nint.Zero) return nint.Zero;
            return Marshal.ReadIntPtr(vtable + nint.Size); // vtable[1] = OnReceivePacket
        }
        catch
        {
            return nint.Zero;
        }
    }

    private static nint Unwrap(object? val)
    {
        if (val is nint ni) return ni;
        if (val is IntPtr pi) return pi;
        var t = val?.GetType();
        var v = t?.GetProperty("Value")?.GetValue(val)
             ?? t?.GetField("Value", BindingFlags.Public | BindingFlags.Instance)?.GetValue(val);
        if (v is nint n2) return n2;
        if (v is IntPtr p2) return p2;
        return nint.Zero;
    }

    private void OnReceivePacket(nint dispatcher, uint targetId, nint packetPtr)
    {
        _hook!.Original(dispatcher, targetId, packetPtr);
        try
        {
            if (packetPtr == nint.Zero) return;
            MatchPacket((byte*)packetPtr);
        }
        catch (Exception ex)
        {
            _log.Debug($"TreasurePredictor 包解析异常: {ex.Message}");
        }
    }

    private void MatchPacket(byte* raw)
    {
        // 不同包类型（16B/32B 头）的包体起始偏移候选
        int[] offsets = { 0x00, 0x10, 0x20 };
        foreach (var bodyOff in offsets)
        {
            // ── 转盘召唤：body[24]=level(uint)，body[40]=resultType(byte) ──
            uint level = *(uint*)(raw + bodyOff + 24);
            string? source = level switch
            {
                7636061 => "G10 运河宝物库神殿",
                8508181 => "G12 梦羽宝殿",
                9413549 => "G15 育体宝殿",
                _ => null,
            };
            if (source != null)
            {
                byte rt = *(raw + bodyOff + 40);
                // 转盘召唤结果（含召唤失败；没有“转盘结束”这种结果）
                string? value = rt switch
                {
                    191 => "下级召唤",
                    192 => "中级召唤",
                    193 => "上级召唤",
                    194 => "召唤式变动",
                    195 => "特殊召唤",
                    196 => "召唤失败",
                    _ => null,
                };
                if (value != null)
                {
                    OnWheel?.Invoke(source, value);
                    return;
                }
            }

            // ── 开门结果：body[16]=flag(0x04482C03)，body[32]=round，body[40]=result ──
            uint flag = *(uint*)(raw + bodyOff + 16);
            if (flag == 0x04482C03u)
            {
                uint round = *(uint*)(raw + bodyOff + 32) + 1;
                uint res = *(uint*)(raw + bodyOff + 40);
                OnGate?.Invoke(round, res == 1);
                return;
            }
        }
    }

    public void Dispose()
    {
        try { _hook?.Disable(); } catch { }
        _hook = null;
    }
}
