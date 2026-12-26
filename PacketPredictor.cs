using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Network;
using Reloaded.Hooks;
using Reloaded.Hooks.Definitions;

namespace TreasureHunter;

/// <summary>
/// 网络包实时预测 - 钩住 PacketDispatcher.HandleActorControlPacket，
/// 捕获 LogMessage(6998 转盘召唤 / 9365 开门)，先于客户端动画给出提前结果。
/// 特征→结果映射通过聊天确认自校准；不依赖可变 opcode。
/// </summary>
public class PacketPredictor : IDisposable
{
    public record PacketEvent(uint MessageId, uint Round, uint P3, uint P4, DateTime Time);

    private readonly IPluginLog _log;
    private readonly Configuration _cfg;
    private IHook<HandleActorControlDelegate>? _hook;
    private readonly ConcurrentQueue<PacketEvent> _queue = new();
    private readonly List<Pending> _pending = new();
    private readonly Random _rng = new();

    public string Status { get; private set; } = "未启用";
    public readonly List<(string tier, string label, uint round, DateTime time)> EarlyResults = new();
    /// <summary>捕获到的目标包计数（诊断用）</summary>
    public int CapturedCount { get; private set; }
    /// <summary>最近原始包特征（诊断用）</summary>
    public readonly List<string> RawLog = new();
    /// <summary>产出提前结果时触发（供频道发送）</summary>
    public event Action<string>? ResultProduced;

    // 原生签名：10×uint + GameObjectId(8B) + bool(1B)
    private delegate void HandleActorControlDelegate(
        uint a0, uint a1, uint a2, uint a3, uint a4, uint a5,
        uint a6, uint a7, uint a8, uint a9, ulong a10, byte a11);

    private class Pending
    {
        public PacketEvent Ev = null!;
        public string Tier = "";
        public string Key = "";
    }

    public PacketPredictor(Configuration cfg, IPluginLog log)
    {
        _cfg = cfg;
        _log = log;
    }

    /// <summary>启用时安装钩子；失败自动降级</summary>
    public void Enable()
    {
        if (_hook != null) return;
        try
        {
            long addr = (long)PacketDispatcher.Addresses.HandleActorControlPacket.Value;
            if (addr == 0)
            {
                Status = "未找到网络入口（本客户端不支持）";
                return;
            }
            var hooks = new ReloadedHooks();
            _hook = hooks.CreateHook<HandleActorControlDelegate>(Detour, addr);
            _hook.Activate();
            Status = "钩子已安装";
        }
        catch (Exception ex)
        {
            Status = "钩子安装失败: " + ex.Message;
            _log.Warning($"PacketPredictor hook failed: {ex}");
            _hook = null;
        }
    }

    public void Disable()
    {
        try { _hook?.Disable(); } catch { }
        _hook = null;
        Status = "未启用";
    }

    private void Detour(uint a0, uint a1, uint a2, uint a3, uint a4, uint a5,
                        uint a6, uint a7, uint a8, uint a9, ulong a10, byte a11)
    {
        try
        {
            // a1=category, a2=param1(messageId), a3=param2(value/轮数), a4/a5=特征
            if (_cfg.PacketPredictEnabled && (a2 == 6998 || a2 == 9365))
            {
                if (_cfg.PacketDebug)
                    _log.Info($"[PacketPredict] cat={a1:X4} id={a2} round={a3} p3={a4:X8} p4={a5:X8}");
                // 不限类别：messageId 已足够特异（兼容不同客户端类别差异）
                CapturedCount++;
                RawLog.Insert(0, $"cat={a1:X4} id={a2} round={a3} p3={a4:X8} p4={a5:X8}");
                while (RawLog.Count > 8) RawLog.RemoveAt(RawLog.Count - 1);
                _queue.Enqueue(new PacketEvent(a2, a3, a4, a5, DateTime.Now));
            }
        }
        catch (Exception ex)
        {
            _log.Debug($"PacketPredict detour error: {ex.Message}");
        }
        _hook!.OriginalFunction(a0, a1, a2, a3, a4, a5, a6, a7, a8, a9, a10, a11);
    }

    /// <summary>主线程每帧调用：消费队列、匹配聊天确认、产出提前结果</summary>
    public void Tick(TreasureData data, string? summonObserved, bool? doorObserved)
    {
        if (!_cfg.PacketPredictEnabled) return;

        while (_queue.TryDequeue(out var ev))
        {
            var tier = data.CurrentTier;
            if (tier is not ("G10" or "G12" or "G15")) continue;
            var key = $"{ev.MessageId}:{ev.P3}:{ev.P4}";
            bool dup = false;
            foreach (var pd in _pending)
                if (pd.Key == key && pd.Ev.Round == ev.Round && (ev.Time - pd.Ev.Time).TotalSeconds < 5) dup = true;
            if (dup) continue;

            if (_cfg.PacketCalLabel.TryGetValue(key, out var label) &&
                _cfg.PacketCalCount.TryGetValue(key, out var cnt) && cnt >= 1)
            {
                Push(tier, label, ev.Round, ev.Time);
            }
            else
            {
                _pending.Add(new Pending { Ev = ev, Tier = tier, Key = key });
            }
        }

        if (summonObserved != null || doorObserved != null)
        {
            for (int i = _pending.Count - 1; i >= 0; i--)
            {
                var pd = _pending[i];
                bool match = pd.Ev.MessageId == 6998 ? summonObserved != null : doorObserved != null;
                if (!match) continue;
                string label = pd.Ev.MessageId == 6998
                    ? $"召唤:{summonObserved}"
                    : (doorObserved == true ? "开门:成功" : "开门:失败");
                _cfg.PacketCalLabel[pd.Key] = label;
                _cfg.PacketCalCount.TryGetValue(pd.Key, out var c);
                _cfg.PacketCalCount[pd.Key] = c + 1;
                Push(pd.Tier, label + "(校准)", pd.Ev.Round, DateTime.Now);
                _pending.RemoveAt(i);
            }
        }

        for (int i = _pending.Count - 1; i >= 0; i--)
        {
            var pd = _pending[i];
            if ((DateTime.Now - pd.Ev.Time).TotalSeconds > 8)
            {
                if (pd.Ev.MessageId == 9365)
                {
                    _cfg.PacketCalLabel[pd.Key] = "开门:失败";
                    _cfg.PacketCalCount.TryGetValue(pd.Key, out var c);
                    _cfg.PacketCalCount[pd.Key] = c + 1;
                }
                _pending.RemoveAt(i);
            }
        }
    }

    private void Push(string tier, string label, uint round, DateTime time)
    {
        EarlyResults.Insert(0, (tier, label, round, time));
        while (EarlyResults.Count > 12) EarlyResults.RemoveAt(EarlyResults.Count - 1);
        ResultProduced?.Invoke($"{tier} 轮{round} → {label}");
    }

    /// <summary>选门骰子：2 选 1 / 3 选 1</summary>
    public string RollDice(int choices)
    {
        string[] two = { "左", "右" };
        string[] three = { "左", "中", "右" };
        var arr = choices == 3 ? three : two;
        return arr[_rng.Next(arr.Length)];
    }

    public int CalibratedCount => _cfg.PacketCalLabel.Count;

    public void Dispose() => Disable();
}
