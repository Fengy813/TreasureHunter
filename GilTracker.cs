using System;
using System.Collections.Generic;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Plugin.Services;

namespace TreasureHunter;

/// <summary>
/// 金币余额监控 — 检测买图支出（余额减少 + 最近悬停过藏宝图物品）
/// </summary>
public class GilTracker
{
    private readonly IGameGui _gameGui;
    private readonly IDataManager _dataManager;
    private readonly IChatGui _chatGui;
    private readonly TreasureData _data;

    private long _lastGil = -1;
    private DateTime _lastGilPoll = DateTime.MinValue;
    private string _lastMapItem = "";
    private DateTime _lastMapHoverAt = DateTime.MinValue;
    private readonly Dictionary<uint, string> _itemNameCache = new();

    /// <summary>悬停藏宝图后的有效窗口（秒）：覆盖 市场布告板选购 → 确认购买 的操作时间</summary>
    private const double MapHoverWindowSec = 12;

    public GilTracker(IGameGui gameGui, IDataManager dataManager, IChatGui chatGui, TreasureData data)
    {
        _gameGui = gameGui;
        _dataManager = dataManager;
        _chatGui = chatGui;
        _data = data;
    }

    /// <summary>每帧调用（内部 300ms 节流）</summary>
    public void Tick()
    {
        var now = DateTime.Now;
        if ((now - _lastGilPoll).TotalMilliseconds < 300) return;
        _lastGilPoll = now;

        var hover = _gameGui.HoveredItem;
        if (hover != 0)
        {
            var h = hover;
            if (h > 1_000_000) h -= 1_000_000; // HQ 物品 ID 偏移
            if (h > 0 && h <= uint.MaxValue)
            {
                var name = ItemName((uint)h);
                if (IsTreasureMapName(name))
                {
                    _lastMapItem = name;
                    _lastMapHoverAt = now;
                }
                else
                {
                    // 悬停到非藏宝图物品：清除上次记录，避免误判
                    _lastMapItem = "";
                }
            }
        }

        long gil = ReadGil();
        if (gil < 0) return;
        if (_lastGil < 0) { _lastGil = gil; return; }
        if (gil >= _lastGil) { _lastGil = gil; return; }

        var delta = _lastGil - gil;
        _lastGil = gil;

        // 交易付钱 / 传送费有聊天日志单独记账，避免同一笔金币减少重复算作买图
        if ((now - _data.LastGilExpenseLogAt).TotalSeconds < 3) return;

        if (string.IsNullOrEmpty(_lastMapItem) || (now - _lastMapHoverAt).TotalSeconds > MapHoverWindowSec) return;

        _data.AddMapPurchaseCost(delta);
        _chatGui.Print($"[挖宝会计] 自动记录买图: {_lastMapItem} ≈ {delta:N0} G");
    }

    /// <summary>藏宝图物品名（如「陈旧的……藏宝图」）</summary>
    private static bool IsTreasureMapName(string name)
        => !string.IsNullOrEmpty(name) && (name.Contains("宝图") || name.Contains("地图"));

    private static unsafe long ReadGil()
    {
        try
        {
            var m = FFXIVClientStructs.FFXIV.Client.Game.InventoryManager.Instance();
            return m == null ? -1 : m->GetGil();
        }
        catch { return -1; }
    }

    private string ItemName(uint itemId)
    {
        if (_itemNameCache.TryGetValue(itemId, out var name)) return name;
        try
        {
            var row = _dataManager.GetExcelSheet<Lumina.Excel.Sheets.Item>()?.GetRowOrDefault(itemId);
            name = row?.Name.ToString() ?? "";
            _itemNameCache[itemId] = name;
            return name;
        }
        catch { return ""; }
    }
}
