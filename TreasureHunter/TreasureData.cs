using System;
using System.Collections.Generic;
using System.Linq;

namespace TreasureHunter;

/// <summary>
/// 挖宝数据统计引擎 - 计数器语义对齐 ACT 挖宝会计(分离版) v7.50.6
/// tb_mapnum/tb_lvtumapnum/tb_mwnum/tb_zuinum/tb_shendian/tb_money/tb_workmoney
/// 分层：G8/G10/G12/G14/G15/G17/G18/绿图；选门序列、转盘层数、额外怪成功/失败
/// </summary>
public class TreasureData
{
    #region 全局计数器（对应XML变量）
    /// <summary>tb_mapnum 地图数</summary>
    public int MapNum { get; set; }

    /// <summary>tb_lvtumapnum 绿图数</summary>
    public int GreenMapNum { get; set; }

    /// <summary>tb_mwnum 魔纹/出洞数</summary>
    public int PortalNum { get; set; }

    /// <summary>tb_zuinum 总底数</summary>
    public int BottomNum { get; set; }

    /// <summary>tb_shendian 神殿数</summary>
    public int TempleNum { get; set; }

    /// <summary>tb_money 系统金（万G）</summary>
    public double Gil { get; set; }

    /// <summary>tb_workmoney 交易工资记录（万G）</summary>
    public double WorkMoney { get; set; }

    public DateTime StartTime { get; set; } = DateTime.Now;
    #endregion

    #region 分层统计
    /// <summary>各层统计（G8/G10/G12/G14/G15/G17/G18/绿图）</summary>
    public Dictionary<string, TierStats> Tiers { get; set; } = new();

    public TierStats Tier(string key)
    {
        if (!Tiers.TryGetValue(key, out var t))
        {
            t = new TierStats();
            Tiers[key] = t;
        }
        return t;
    }
    #endregion

    #region 转盘层数（全神殿计算）
    /// <summary>下/小梦、中/中梦、上/大梦、变动、特/奇梦</summary>
    public Dictionary<string, int> Floors { get; set; } = new();

    public void AddFloor(string category)
    {
        Floors.TryGetValue(category, out var n);
        Floors[category] = n + 1;
    }

    public int Floor(string category) => Floors.TryGetValue(category, out var n) ? n : 0;
    #endregion

    #region 掉落
    /// <summary>tb_获得&lt;item&gt; 全局掉落计数</summary>
    public Dictionary<string, int> Items { get; set; } = new();

    public void AddItem(string name, int count, string tier)
    {
        Items.TryGetValue(name, out var n);
        Items[name] = n + count;
        if (!string.IsNullOrEmpty(tier))
        {
            var t = Tier(tier);
            t.Items.TryGetValue(name, out var tn);
            t.Items[name] = tn + count;
        }
        Events.Add(new TreasureEvent { Time = DateTime.Now, Type = TreasureEventType.ItemLooted, Description = $"获得 {name} x{count}" });
    }

    public double TotalItemValue(Configuration cfg) =>
        Items.Sum(kv => kv.Value * (cfg.ItemPrices.TryGetValue(kv.Key, out var p) ? p : 0));

    public double TotalItemBonus(Configuration cfg) =>
        Items.Sum(kv => kv.Value * (cfg.ItemBonusWage.TryGetValue(kv.Key, out var b) ? b : 0) * cfg.WorkerCount);
    #endregion

    #region 额外怪（洋葱/宝团/大象 成功/失败）
    public int OnionSuccess { get; set; }
    public int OnionFail { get; set; }
    public int TuanSuccess { get; set; }
    public int TuanFail { get; set; }
    public int ElephantSuccess { get; set; }
    public int ElephantFail { get; set; }
    #endregion

    #region 招募信息
    public string RecruitmentText { get; set; } = "";
    public string RecruitmentLeader { get; set; } = "";
    public string LastLeader { get; set; } = "";
    #endregion

    #region 当前副本状态
    public string CurrentDungeon { get; set; } = "";
    public string CurrentTier { get; set; } = "";
    public bool CurrentIsTemple { get; set; }
    public bool ReachedBottom { get; set; }
    public bool ZpBossDown { get; set; }
    public bool XmBossDown { get; set; }
    public bool ElephantDown { get; set; }

    /// <summary>当前选门路径（未结算）</summary>
    public List<string> CurrentDoorPath { get; set; } = new();

    /// <summary>当前魔纹内层数显示</summary>
    public List<string> CurrentPortalFloors { get; set; } = new();
    #endregion

    #region 事件日志
    public List<TreasureEvent> Events { get; set; } = new();
    #endregion

    /// <summary>重置（1.1挖宝重置）</summary>
    public void Reset()
    {
        MapNum = 0; GreenMapNum = 0; PortalNum = 0; BottomNum = 0; TempleNum = 0;
        Gil = 0; WorkMoney = 0;
        Tiers.Clear(); Floors.Clear(); Items.Clear();
        OnionSuccess = OnionFail = TuanSuccess = TuanFail = ElephantSuccess = ElephantFail = 0;
        RecruitmentText = ""; RecruitmentLeader = "";
        CurrentDungeon = ""; CurrentTier = ""; CurrentIsTemple = false;
        ReachedBottom = ZpBossDown = XmBossDown = ElephantDown = false;
        CurrentDoorPath.Clear(); CurrentPortalFloors.Clear();
        Events.Clear();
        StartTime = DateTime.Now;
    }

    /// <summary>4.0地图数 / 各层地图数</summary>
    public void AddMap()
    {
        MapNum++;
        if (!string.IsNullOrEmpty(CurrentTier))
            Tier(CurrentTier).MapNum++;
        Events.Add(new TreasureEvent { Time = DateTime.Now, Type = TreasureEventType.MapUsed, Description = $"地图 {MapNum}" });
    }

    /// <summary>4.5手动设置地图数</summary>
    public void AdjustMaps(char op, int n)
    {
        MapNum = op switch
        {
            '+' => MapNum + n,
            '-' => Math.Max(0, MapNum - n),
            '*' => MapNum * n,
            _ => n
        };
    }

    /// <summary>副本开始（神殿数量/绿图地图数/启动）</summary>
    public void StartDuty(string name, string tier, bool isTemple)
    {
        CurrentDungeon = name;
        CurrentTier = tier;
        CurrentIsTemple = isTemple;
        ReachedBottom = ZpBossDown = XmBossDown = ElephantDown = false;
        CurrentDoorPath.Clear();
        CurrentPortalFloors.Clear();

        if (isTemple) TempleNum++;
        if (name == "运河宝物库深层")
        {
            GreenMapNum++;
            MapNum++;
            Tier("绿图").MapNum++;
        }
        Events.Add(new TreasureEvent { Time = DateTime.Now, Type = TreasureEventType.DutyStart, Description = $"进入 {name}" });
    }

    /// <summary>5.0魔纹</summary>
    public void AddPortal()
    {
        PortalNum++;
        CurrentPortalFloors.Clear();
        Events.Add(new TreasureEvent { Time = DateTime.Now, Type = TreasureEventType.PortalAppeared, Description = $"魔纹 {PortalNum}" });
    }

    /// <summary>4.4最终区</summary>
    public void AddBottom()
    {
        BottomNum++;
        ReachedBottom = true;
        Events.Add(new TreasureEvent { Time = DateTime.Now, Type = TreasureEventType.BottomReached, Description = $"下底 {BottomNum}" });
    }

    /// <summary>1.4记录金币 / 1.5记录工资（输入为原始金币数）</summary>
    public void AddGil(double rawGil) => Gil += rawGil / 10000.0;
    public void AddWorkMoney(double rawGil) => WorkMoney += rawGil / 10000.0;

    /// <summary>选门位置记录1</summary>
    public void AddDoorPosition(string pos)
    {
        CurrentDoorPath.Add(pos);
    }

    /// <summary>选门位置记录2：结算当前路径到对应层</summary>
    public void FinalizeDoorPath()
    {
        if (CurrentDoorPath.Count == 0) return;
        var key = string.IsNullOrEmpty(CurrentTier) ? "G8" : CurrentTier;
        Tier(key).DoorRuns.Add(string.Join("-", CurrentDoorPath));
        CurrentDoorPath.Clear();
    }

    /// <summary>boss击倒（各层选门/转盘下底 + 额外怪成功）</summary>
    public void BossDefeated(string tier, bool isZp, bool isElephant)
    {
        var t = Tier(tier);
        if (isElephant)
        {
            t.ZpBottom++;
            ElephantDown = true;
            ElephantSuccess++;
        }
        else if (isZp)
        {
            t.ZpBottom++;
            ZpBossDown = true;
            OnionSuccess++;
        }
        else
        {
            t.XmBottom++;
            XmBossDown = true;
            TuanSuccess++;
        }
        Events.Add(new TreasureEvent { Time = DateTime.Now, Type = TreasureEventType.BossDown, Description = $"{tier} {(isZp ? "转盘" : "选门")}下底" });
    }

    /// <summary>副本结束（4.3出洞计图 + 8.失败记录 + 选门结算）</summary>
    public string EndDuty()
    {
        FinalizeDoorPath();

        if (CurrentIsTemple && !ZpBossDown) OnionFail++;
        if (!CurrentIsTemple && CurrentTier != "绿图" && !XmBossDown && !string.IsNullOrEmpty(CurrentTier)) TuanFail++;
        if (CurrentTier == "绿图" && !ElephantDown) ElephantFail++;

        var summary = $"完成地图数: {MapNum}　绿图: {GreenMapNum}　洞: {PortalNum}　底: {BottomNum}";
        Events.Add(new TreasureEvent { Time = DateTime.Now, Type = TreasureEventType.DutyEnd, Description = summary });

        CurrentDungeon = ""; CurrentTier = ""; CurrentIsTemple = false;
        return summary;
    }

    #region 盈亏
    public double CalculateRevenue(Configuration cfg) => TotalItemValue(cfg) + Gil;

    public double CalculateCost(Configuration cfg)
    {
        double wage = cfg.UseRecordedWage
            ? WorkMoney
            : cfg.WorkerCount * cfg.WagePerMapPerPerson * MapNum;
        double mapCost = cfg.MapCostPerMap * MapNum;
        return wage + mapCost + cfg.AdditionalCost + TotalItemBonus(cfg);
    }

    public double CalculateProfit(Configuration cfg) => CalculateRevenue(cfg) - CalculateCost(cfg);
    #endregion

    public string GetDurationDescription()
    {
        var span = DateTime.Now - StartTime;
        if (span.TotalHours >= 1) return $"{(int)span.TotalHours}小时{span.Minutes}分钟";
        return $"{span.Minutes}分钟{span.Seconds}秒";
    }

    /// <summary>生成快照</summary>
    public SessionSnapshot CreateSnapshot(Configuration cfg)
    {
        var routes = new List<string>();
        foreach (var kv in Tiers)
        {
            if (kv.Value.DoorRuns.Count > 0)
                routes.Add($"{kv.Key}选门:{string.Join("/", kv.Value.DoorRuns)}");
        }
        return new SessionSnapshot
        {
            Time = DateTime.Now,
            MapNum = MapNum,
            GreenMapNum = GreenMapNum,
            PortalNum = PortalNum,
            BottomNum = BottomNum,
            TempleNum = TempleNum,
            Gil = Gil,
            WorkMoney = WorkMoney,
            Revenue = CalculateRevenue(cfg),
            Cost = CalculateCost(cfg),
            Profit = CalculateProfit(cfg),
            Items = Items.Select(kv => $"{kv.Key} x{kv.Value}").ToList(),
            RouteSummary = string.Join("　", routes)
        };
    }
}

/// <summary>单层统计</summary>
public class TierStats
{
    public int MapNum { get; set; }
    /// <summary>选门下底数</summary>
    public int XmBottom { get; set; }
    /// <summary>转盘下底数</summary>
    public int ZpBottom { get; set; }
    /// <summary>已结算的选门路径</summary>
    public List<string> DoorRuns { get; set; } = new();
    /// <summary>该层掉落</summary>
    public Dictionary<string, int> Items { get; set; } = new();
}

public enum TreasureEventType
{
    MapUsed, PortalAppeared, GilEarned, ItemLooted, FloorReached,
    DoorChosen, SessionSplit, DutyStart, DutyEnd, BottomReached, BossDown
}

public class TreasureEvent
{
    public DateTime Time { get; set; }
    public TreasureEventType Type { get; set; }
    public string Description { get; set; } = "";
}