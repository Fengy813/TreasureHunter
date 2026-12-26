using System;
using System.Collections.Generic;
using System.Linq;

namespace TreasureHunter;

/// <summary>
/// 挖宝数据统计引擎 - 全局计数器/分层/路线/额外怪
/// 分层：G8/G10/G12/G14/G15/G17/G18/绿图；选门序列、转盘层数、额外怪成功/失败
/// </summary>
public class TreasureData
{
    /// <summary>样本统计上限（张/条）</summary>
    public const int SampleCap = 10_000_000;

    // 当前魔纹门内状态（额外怪按"每个魔纹"结算，修复跨魔纹串计）
    private bool _portalActive;
    private string _portalKind = "";

    #region 全局计数器
    /// <summary>地图数</summary>
    public int MapNum { get; set; }

    /// <summary>绿图数</summary>
    public int GreenMapNum { get; set; }

    /// <summary>魔纹/出洞数</summary>
    public int PortalNum { get; set; }

    /// <summary>总底数</summary>
    public int BottomNum { get; set; }

    /// <summary>神殿数</summary>
    public int TempleNum { get; set; }

    /// <summary>系统金（G，精确到个位）</summary>
    public double Gil { get; set; }

    /// <summary>交易工资记录（G，精确到个位）</summary>
    public double WorkMoney { get; set; }

    /// <summary>传送费累计（G）</summary>
    public double TeleportCost { get; set; }

    /// <summary>购买地图累计（G）</summary>
    public double MapPurchaseCost { get; set; }

    public DateTime StartTime { get; set; } = DateTime.Now;
    #endregion

    #region 耗时计时（手动开始/暂停）
    private TimeSpan _accum = TimeSpan.Zero;
    private DateTime? _runStart = DateTime.Now;
    public bool TimerRunning { get; private set; } = true;

    public void ToggleTimer()
    {
        if (TimerRunning)
        {
            if (_runStart.HasValue) _accum += DateTime.Now - _runStart.Value;
            _runStart = null;
            TimerRunning = false;
        }
        else
        {
            _runStart = DateTime.Now;
            TimerRunning = true;
        }
    }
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
    /// <summary>全局掉落计数</summary>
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
        Items.Sum(kv => kv.Value * PriceOf(cfg, kv.Key) * 10000);

    public double TotalItemBonus(Configuration cfg) =>
        Items.Sum(kv => kv.Value * (cfg.ItemBonusWage.TryGetValue(kv.Key, out var b) ? b : 0) * 10000);

    /// <summary>有效单价（万G）：自动估值开启且有市价时用市价，否则手动单价</summary>
    public static double PriceOf(Configuration cfg, string name)
    {
        if (cfg.PriceLocked.TryGetValue(name, out var locked) && locked)
            return cfg.ItemPrices.TryGetValue(name, out var mp) ? mp : 0;
        if (cfg.AutoPriceEnabled && cfg.LivePrices.TryGetValue(name, out var live)) return live;
        return cfg.ItemPrices.TryGetValue(name, out var p) ? p : 0;
    }

    /// <summary>事件日志上限（环形裁剪）</summary>
    public void TrimEvents(int max = 2000)
    {
        if (Events.Count > max) Events.RemoveRange(0, Events.Count - max);
    }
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
        TeleportCost = 0; MapPurchaseCost = 0;
        Tiers.Clear(); Floors.Clear(); Items.Clear();
        OnionSuccess = OnionFail = TuanSuccess = TuanFail = ElephantSuccess = ElephantFail = 0;
        RecruitmentText = ""; RecruitmentLeader = "";
        CurrentDungeon = ""; CurrentTier = ""; CurrentIsTemple = false;
        ReachedBottom = ZpBossDown = XmBossDown = ElephantDown = false;
        CurrentDoorPath.Clear(); CurrentPortalFloors.Clear();
        Events.Clear();
        StartTime = DateTime.Now;
        _accum = TimeSpan.Zero;
        _runStart = DateTime.Now;
        TimerRunning = true;
    }

    /// <summary>地图数 / 各层地图数</summary>
    public void AddMap(Configuration cfg)
    {
        MapNum++;
        if (!string.IsNullOrEmpty(CurrentTier))
        {
            Tier(CurrentTier).MapNum++;
        }
        Events.Add(new TreasureEvent { Time = DateTime.Now, Type = TreasureEventType.MapUsed, Description = $"地图 {MapNum}" });
    }

    /// <summary>手动设置地图数</summary>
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
    public void StartDuty(string name, string tier, bool isTemple, Configuration cfg)
    {
        CurrentDungeon = name;
        CurrentTier = tier;
        CurrentIsTemple = isTemple;
        ReachedBottom = ZpBossDown = XmBossDown = ElephantDown = false;
        CurrentDoorPath.Clear();
        CurrentPortalFloors.Clear();
        _portalActive = false;
        _portalKind = "";

        if (isTemple) TempleNum++;
        if (name == "运河宝物库深层")
        {
            GreenMapNum++;
            MapNum++;
            Tier("绿图").MapNum++;
        }
        Events.Add(new TreasureEvent { Time = DateTime.Now, Type = TreasureEventType.DutyStart, Description = $"进入 {name}" });
    }

    /// <summary>魔纹</summary>
    public void AddPortal()
    {
        EvaluatePortal(); // 结算上一个魔纹的额外怪成败
        PortalNum++;
        CurrentPortalFloors.Clear();
        ZpBossDown = XmBossDown = ElephantDown = false;
        _portalActive = true;
        _portalKind = CurrentIsTemple ? "temple" : (CurrentTier == "绿图" ? "green" : "canal");
        Events.Add(new TreasureEvent { Time = DateTime.Now, Type = TreasureEventType.PortalAppeared, Description = $"魔纹 {PortalNum}" });
    }

    /// <summary>按魔纹结算额外怪：转盘=洋葱 / 选门=宝团 / 绿图=大象</summary>
    private void EvaluatePortal()
    {
        if (!_portalActive) return;
        switch (_portalKind)
        {
            case "temple": if (ZpBossDown) OnionSuccess++; else OnionFail++; break;
            case "canal": if (XmBossDown) TuanSuccess++; else TuanFail++; break;
            case "green": if (ElephantDown) ElephantSuccess++; else ElephantFail++; break;
        }
        _portalActive = false;
    }

    /// <summary>最终区</summary>
    public void AddBottom()
    {
        BottomNum++;
        ReachedBottom = true;
        Events.Add(new TreasureEvent { Time = DateTime.Now, Type = TreasureEventType.BottomReached, Description = $"下底 {BottomNum}" });
    }

    /// <summary>记录金币 / 记录工资（原始金币数，精确到个位）</summary>
    public void AddGil(double rawGil) => Gil += rawGil;
    public void AddWorkMoney(double rawGil) => WorkMoney += rawGil;

    /// <summary>记录传送费 / 购买地图消耗（G）</summary>
    public void AddTeleportCost(double g) => TeleportCost += g;
    public void AddMapPurchaseCost(double g) => MapPurchaseCost += g;

    /// <summary>工资支出：模块开启=推算，关闭=交易记录</summary>
    public double WageCost(Configuration cfg) => cfg.WageModuleEnabled
        ? cfg.WorkerCount * cfg.WagePerMapPerPerson * MapNum * 10000
        : WorkMoney;

    /// <summary>选门位置记录1</summary>
    public void AddDoorPosition(string pos)
    {
        CurrentDoorPath.Add(pos switch { "一" => "1", "二" => "2", "三" => "3", _ => pos });
    }

    /// <summary>选门位置记录2：结算当前路径到对应层</summary>
    public void FinalizeDoorPath()
    {
        if (CurrentDoorPath.Count == 0) return;
        var key = string.IsNullOrEmpty(CurrentTier) ? "G8" : CurrentTier;
        var digits = string.Concat(CurrentDoorPath.Where(p => p != "X"));
        Tier(key).DoorRuns.Add($"{DateTime.Now:HH:mm} {digits}");
        CurrentDoorPath.Clear();
    }

    /// <summary>层→地图简称（报表/路线显示用）</summary>
    public static string TierMapName(string tier) => tier switch
    {
        "G8" => "水城",
        "G10" => "运河",
        "G12" => "梦羽",
        "G14" => "百宝城",
        "G15" => "育体宝殿",
        "G17" => "天坑",
        "G18" => "巡梦金库",
        "绿图" => "深层运河",
        _ => tier,
    };

    /// <summary>中文数字/分隔符归一为阿拉伯数字连写（兼容旧存档）</summary>
    public static string NormalizeRouteDigits(string s)
    {
        var sb = new System.Text.StringBuilder();
        foreach (var ch in s)
        {
            switch (ch)
            {
                case '一': sb.Append('1'); break;
                case '二': sb.Append('2'); break;
                case '三': sb.Append('3'); break;
                case '四': sb.Append('4'); break;
                case '五': sb.Append('5'); break;
                case '六': sb.Append('6'); break;
                case '七': sb.Append('7'); break;
                case '八': sb.Append('8'); break;
                case '九': sb.Append('9'); break;
                case '十': sb.Append("10"); break;
                case '-': case '－': break;
                case '/': sb.Append(' '); break;
                default: sb.Append(ch); break;
            }
        }
        return sb.ToString();
    }

    /// <summary>单条路线显示：[序号 时间]地图: 数字连写</summary>
    public static string FormatRun(string entry, int index, string mapName)
    {
        var sp = entry.Split(new[] { ' ' }, 2);
        var time = sp.Length == 2 ? sp[0] : "";
        var digits = NormalizeRouteDigits(sp.Length == 2 ? sp[1] : sp[0]).Replace(" ", "");
        var bracket = string.IsNullOrEmpty(time) ? $"[{index:D2}]" : $"[{index:D2} {time}]";
        return $"{bracket}{mapName}: {digits}";
    }

    /// <summary>快照路线串归一＋逐条加序号</summary>
    public static string FormatRouteSummary(string s)
    {
        if (string.IsNullOrEmpty(s)) return s;
        var parts = s.Split('　');
        var outp = new List<string>();
        for (int i = 0; i < parts.Length; i++)
        {
            var p = parts[i];
            var cb = p.IndexOf(']');
            if (p.StartsWith("[") && cb > 0)
            {
                var inner = p.Substring(1, cb - 1);
                var rest = p.Substring(cb + 1);
                var colon = rest.IndexOf(':');
                var map = colon > 0 ? rest.Substring(0, colon) : "";
                var body = colon > 0 ? rest.Substring(colon + 1) : rest;
                var digits = NormalizeRouteDigits(body).Replace(" ", "");
                var bracket = string.IsNullOrEmpty(inner) ? $"[{i + 1:D2}]" : $"[{i + 1:D2} {inner}]";
                outp.Add($"{bracket}{map}: {digits}");
            }
            else outp.Add(NormalizeRouteDigits(p));
        }
        return string.Join("　", outp);
    }

    /// <summary>当前任务逐层记录（含进行中层，供主界面阅读）</summary>
    public List<SiteLayer> SiteVisibleLayers
    {
        get
        {
            var l = new List<SiteLayer>(_siteTask?.layers ?? new List<SiteLayer>());
            if (_siteLayer != null) l.Add(_siteLayer);
            return l;
        }
    }

    /// <summary>boss击倒（各层选门/转盘下底 + 额外怪成功）</summary>
    public void BossDefeated(string tier, bool isZp, bool isElephant)
    {
        var t = Tier(tier);
        if (isElephant)
        {
            t.ZpBottom++;
            ElephantDown = true;
        }
        else if (isZp)
        {
            t.ZpBottom++;
            ZpBossDown = true;
        }
        else
        {
            t.XmBottom++;
            XmBossDown = true;
        }
        Events.Add(new TreasureEvent { Time = DateTime.Now, Type = TreasureEventType.BossDown, Description = $"{tier} {(isZp ? "转盘" : "选门")}下底" });
    }

    /// <summary>副本结束（4.3出洞计图 + 8.失败记录 + 选门结算）</summary>
    public string EndDuty(Configuration cfg)
    {
        FinalizeDoorPath();

        EvaluatePortal(); // 副本结束结算最后一个魔纹

        var summary = $"完成地图数: {MapNum}　绿图: {GreenMapNum}　洞: {PortalNum}　底: {BottomNum}";
        Events.Add(new TreasureEvent { Time = DateTime.Now, Type = TreasureEventType.DutyEnd, Description = summary });

        CurrentDungeon = ""; CurrentTier = ""; CurrentIsTemple = false;
        return summary;
    }

    #region 盈亏
    public double CalculateRevenue(Configuration cfg) => TotalItemValue(cfg) + Gil;

    public double CalculateCost(Configuration cfg)
    {
        // 工资支出 + 附加(模块开启时) + 物品加工资 + 传送费 + 购买地图
        double add = cfg.WageModuleEnabled ? cfg.AdditionalCost * 10000 : 0;
        return WageCost(cfg) + add + TotalItemBonus(cfg) + TeleportCost + MapPurchaseCost;
    }

    public double CalculateProfit(Configuration cfg) => CalculateRevenue(cfg) - CalculateCost(cfg);
    #endregion

    public string GetDurationDescription()
    {
        var span = _accum + (TimerRunning && _runStart.HasValue ? DateTime.Now - _runStart.Value : TimeSpan.Zero);
        if (span.TotalHours >= 1) return $"{(int)span.TotalHours}小时{span.Minutes}分钟";
        return $"{span.Minutes}分钟{span.Seconds}秒";
    }

    /// <summary>生成快照</summary>
    public SessionSnapshot CreateSnapshot(Configuration cfg)
    {
        var routes = new List<string>();
        foreach (var kv in Tiers)
        {
            foreach (var run in kv.Value.DoorRuns)
            {
                var sp = run.Split(new[] { ' ' }, 2);
                routes.Add(sp.Length == 2 ? $"[{sp[0]}]{TierMapName(kv.Key)}: {sp[1]}" : $"[]{TierMapName(kv.Key)}: {run}");
            }
        }
        return new SessionSnapshot
        {
            Time = DateTime.Now,
            MapNum = MapNum,
            GreenMapNum = GreenMapNum,
            PortalNum = PortalNum,
            BottomNum = BottomNum,
            TempleNum = TempleNum,
            OnionSuccess = OnionSuccess,
            OnionFail = OnionFail,
            TuanSuccess = TuanSuccess,
            TuanFail = TuanFail,
            ElephantSuccess = ElephantSuccess,
            ElephantFail = ElephantFail,
            Gil = Gil,
            WorkMoney = WorkMoney,
            WageCost = WageCost(cfg),
            TeleportCost = TeleportCost,
            MapPurchaseCost = MapPurchaseCost,
            Revenue = CalculateRevenue(cfg),
            Cost = CalculateCost(cfg),
            Profit = CalculateProfit(cfg),
            Items = Items.Select(kv => $"{kv.Key} x{kv.Value}").ToList(),
            RouteSummary = string.Join("　", routes)
        };
    }

    #region 会话存档（掉线保护）
    [Serializable]
    public class SessionState
    {
        public int MapNum, GreenMapNum, PortalNum, BottomNum, TempleNum;
        public double Gil, WorkMoney, TeleportCost, MapPurchaseCost;
        public int OnionSuccess, OnionFail, TuanSuccess, TuanFail, ElephantSuccess, ElephantFail;
        public Dictionary<string, int> Items = new();
        public Dictionary<string, TierStats> Tiers = new();
        public Dictionary<string, int> Floors = new();
        public double AccumSeconds;
        public bool TimerRunning;
        public DateTime SavedAt;
        public string RecruitmentText = "";
    }

    public SessionState ExportState() => new()
    {
        MapNum = MapNum, GreenMapNum = GreenMapNum, PortalNum = PortalNum, BottomNum = BottomNum, TempleNum = TempleNum,
        Gil = Gil, WorkMoney = WorkMoney, TeleportCost = TeleportCost, MapPurchaseCost = MapPurchaseCost,
        OnionSuccess = OnionSuccess, OnionFail = OnionFail, TuanSuccess = TuanSuccess, TuanFail = TuanFail,
        ElephantSuccess = ElephantSuccess, ElephantFail = ElephantFail,
        Items = Items, Tiers = Tiers, Floors = Floors,
        AccumSeconds = (_accum + (TimerRunning && _runStart.HasValue ? DateTime.Now - _runStart.Value : TimeSpan.Zero)).TotalSeconds,
        TimerRunning = TimerRunning,
        SavedAt = DateTime.Now,
        RecruitmentText = RecruitmentText,
    };

    public void ImportState(SessionState s)
    {
        MapNum = s.MapNum; GreenMapNum = s.GreenMapNum; PortalNum = s.PortalNum; BottomNum = s.BottomNum; TempleNum = s.TempleNum;
        Gil = s.Gil; WorkMoney = s.WorkMoney; TeleportCost = s.TeleportCost; MapPurchaseCost = s.MapPurchaseCost;
        OnionSuccess = s.OnionSuccess; OnionFail = s.OnionFail; TuanSuccess = s.TuanSuccess; TuanFail = s.TuanFail;
        ElephantSuccess = s.ElephantSuccess; ElephantFail = s.ElephantFail;
        Items = s.Items ?? new(); Tiers = s.Tiers ?? new(); Floors = s.Floors ?? new();
        _accum = TimeSpan.FromSeconds(s.AccumSeconds);
        TimerRunning = s.TimerRunning;
        _runStart = s.TimerRunning ? DateTime.Now : null;
        RecruitmentText = s.RecruitmentText ?? "";
    }
    #endregion

    #region 观测站对接（人工辅助选门）
    [Serializable]
    public class SiteLayer
    {
        public int layer_num;
        public string? monster;
        public List<object> special_monsters = new();
        public List<string> items = new();
        public string? chosen_door;
        public string? door_time;
        public object? success;
        /// <summary>选门判定来源：auto/manual/glow（供站点隔离溯源）</summary>
        public string? door_source;
    }

    [Serializable]
    public class SiteTask
    {
        public string map_type = "";
        public string? start_time;
        public string? end_time;
        public List<string> party_ids = new();
        public List<SiteLayer> layers = new();
        public string end_reason = "";
        public string source = "TreasureHunter";
        public string plugin_version = "";
        public string nickname = "";
    }

    private SiteTask? _siteTask;
    private SiteLayer? _siteLayer;
    private bool _siteWaiting;
    private string? _siteGlow;
    private int _siteLayerNum;
    private readonly Dictionary<ulong, float> _siteDoors = new();

    private static readonly HashSet<string> SiteMonsters = new()
    {
        "运河绵羊", "运河刺草球", "运河浮蝶", "运河苔小妖",
        "运河裂钳蟹", "运河魔法风扇", "运河石鳍鲨", "运河血飞蛾",
        "运河陀罗", "运河大脚巨猿", "运河海石龟", "运河海栖马",
        "运河阿剌克涅", "运河乌洛里石", "运河守卫", "运河蝎",
        "运河狗灵", "运河榴弹怪", "运河爆弹怪", "运河鸦天狗",
        "运河高牢怪龙", "运河弥诺陶洛斯", "运河紫魔花", "运河树精",
    };
    private static readonly HashSet<string> SiteSpecials = new()
        { "艾卜哈拉木", "运河王后", "鲶鱼精盗贼", "强欲陷阱" };

    public void SiteMonster(string n)
    {
        if (_siteLayer != null && _siteLayer.monster == null) _siteLayer.monster = n;
    }

    public void SiteSpecial(string n, ulong id)
    {
        if (_siteLayer == null) return;
        foreach (var o in _siteLayer.special_monsters)
        {
            if (o is Dictionary<string, object> d && (string)d["name"] == n)
            {
                var ids = (List<ulong>)d["ids"];
                if (!ids.Contains(id)) { ids.Add(id); d["count"] = (int)d["count"] + 1; }
                return;
            }
        }
        _siteLayer.special_monsters.Add(new Dictionary<string, object>
        {
            ["name"] = n, ["ids"] = new List<ulong> { id }, ["count"] = 1,
        });
    }

    public void SiteDoorCandidate(ulong id, float x)
    {
        if (_siteWaiting) _siteDoors[id] = x;
    }

    /// <summary>玩家目标=门实体 → 按 PosX 判定方向并记为选门</summary>
    public void SiteDoorChosen(ulong id)
    {
        if (!_siteWaiting || _siteLayer == null) return;
        if (!_siteDoors.TryGetValue(id, out var x)) return;
        var dir = x > 15 ? "右" : x < -15 ? "左" : (x >= -2 && x <= 2 ? "中" : null);
        if (dir != null) SitePick(dir, "auto");
    }

    public bool SiteDoorWaiting => _siteWaiting && _siteLayer != null;
    public string? SiteMapType => _siteTask?.map_type;

    private static string Iso() => DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ");

    public void SiteStart(string mapType)
    {
        _siteTask = new SiteTask { map_type = mapType, start_time = Iso() };
        _siteLayerNum = 1;
        _siteLayer = new SiteLayer { layer_num = 1 };
        _siteWaiting = false;
        _siteGlow = null;
    }

    public void SiteKey()
    {
        if (_siteTask == null) return;
        if (_siteLayer != null && !_siteWaiting && (_siteLayer.chosen_door != null || _siteLayer.items.Count > 0))
        {
            ResolvePending(_siteLayer.chosen_door != null);
            _siteLayerNum++;
            _siteLayer = new SiteLayer { layer_num = _siteLayerNum };
        }
        _siteWaiting = true;
        _siteGlow = null;
        _siteDoors.Clear();
    }

    public void SiteItem(string name) => _siteLayer?.items.Add(name);

    public void SiteGlow(string dir) => _siteGlow = dir;

    public void SitePick(string dir, string source = "manual")
    {
        if (!SiteDoorWaiting || _siteLayer == null) return;
        _siteLayer.chosen_door = dir;
        _siteLayer.door_time = Iso();
        _siteLayer.door_source = _siteGlow != null ? "glow" : source;
        if (_siteGlow != null) _siteLayer.success = "guaranteed";
        _siteWaiting = false;
    }

    private void ResolvePending(bool ok)
    {
        if (_siteLayer != null && _siteLayer.chosen_door != null && _siteLayer.success == null)
            _siteLayer.success = ok;
        if (_siteLayer != null) _siteTask!.layers.Add(_siteLayer);
        _siteLayer = null;
    }

    public void SiteBottom() => ResolvePending(true);

    public SiteTask? SiteEnd(string reason)
    {
        if (_siteTask == null) return null;
        ResolvePending(reason == "bottom");
        _siteTask.end_time = Iso();
        _siteTask.end_reason = reason;
        var t = _siteTask;
        _siteTask = null;
        _siteLayer = null;
        _siteWaiting = false;
        return t;
    }
    #endregion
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
