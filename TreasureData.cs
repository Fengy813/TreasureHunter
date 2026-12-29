using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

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

    /// <summary>开门数（门图打开门进入下一区的次数）</summary>
    public int DoorNum { get; set; }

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
    private DateTime? _runStart;
    public bool TimerRunning { get; private set; }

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

    /// <summary>每张图最终层数（按完成顺序，纯阿拉伯数字连写用于挖宝查询）</summary>
    public List<int> LayerRuns { get; set; } = new();
    #endregion

    #region 事件日志
    public List<TreasureEvent> Events { get; set; } = new();
    #endregion

    /// <summary>重置（1.1挖宝重置）</summary>
    public void Reset()
    {
        MapNum = 0; GreenMapNum = 0; PortalNum = 0; BottomNum = 0; TempleNum = 0; DoorNum = 0;
        Gil = 0; WorkMoney = 0;
        TeleportCost = 0; MapPurchaseCost = 0;
        Tiers.Clear(); Floors.Clear(); Items.Clear();
        OnionSuccess = OnionFail = TuanSuccess = TuanFail = ElephantSuccess = ElephantFail = 0;
        RecruitmentText = ""; RecruitmentLeader = "";
        CurrentDungeon = ""; CurrentTier = ""; CurrentIsTemple = false;
        ReachedBottom = ZpBossDown = XmBossDown = ElephantDown = false;
        CurrentDoorPath.Clear(); CurrentPortalFloors.Clear(); LayerRuns.Clear();
        _siteHistory.Clear(); _siteTask = null; _siteLayer = null; _lastSiteTask = null; _siteSeq = 0;
        _plateMagicCount = 0;
        Events.Clear();
        StartTime = DateTime.Now;
        _accum = TimeSpan.Zero;
        _runStart = null;
        TimerRunning = false;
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

    /// <summary>工资支出：直接取交易付钱累计（收钱记收入Gil，付钱记支出WorkMoney）</summary>
    public double WageCost(Configuration cfg) => WorkMoney;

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
        // 路线数字=各层实际选门（左1中2右3），而非闸区序号
        var digits = string.Concat((_siteTask?.layers ?? new List<SiteLayer>()).Select(l => DoorDigit(l.chosen_door)))
                   + DoorDigit(_siteLayer?.chosen_door);
        if (digits.Length == 0) digits = string.Concat(CurrentDoorPath.Where(p => p != "X"));
        Tier(key).DoorRuns.Add($"{DateTime.Now:HH:mm} {digits}");
        CurrentDoorPath.Clear();
    }

    /// <summary>选门→路线数字（左1中2右3）</summary>
    public static string DoorDigit(string? d) => d == "左" ? "1" : d == "中" ? "2" : d == "右" ? "3" : "";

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
            var task = _siteTask ?? _lastSiteTask;
            var l = new List<SiteLayer>(task?.layers ?? new List<SiteLayer>());
            if (_siteLayer != null) l.Add(_siteLayer);
            return l;
        }
    }

    /// <summary>最近一次完成的任务（供本次副本记录回看与自检信封）</summary>
    public SiteTask? SiteLastTask => _lastSiteTask;

    /// <summary>已完成的副本历史（最多 50 次，最新在前）</summary>
    public IReadOnlyList<SiteTask> SiteHistory => _siteHistory;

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

        // 记录本张图最终层数（层数计数器：进入副本=1，每次开门+1）
        if (_siteTask != null)
            LayerRuns.Add(_siteLayerNum > 0 ? _siteLayerNum : 1);

        var summary = $"完成地图数: {MapNum}　绿图: {GreenMapNum}　洞: {PortalNum}　底: {BottomNum}";
        Events.Add(new TreasureEvent { Time = DateTime.Now, Type = TreasureEventType.DutyEnd, Description = summary });

        CurrentDungeon = ""; CurrentTier = ""; CurrentIsTemple = false;
        return summary;
    }

    #region 盈亏
    public double CalculateRevenue(Configuration cfg) => TotalItemValue(cfg) + Gil;

    public double CalculateCost(Configuration cfg)
    {
        // 工资支出(交易付钱) + 附加成本 + 物品加工资 + 传送费 + 购买地图
        double add = cfg.AdditionalCost * 10000;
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
        public int MapNum, GreenMapNum, PortalNum, BottomNum, TempleNum, DoorNum;
        public double Gil, WorkMoney, TeleportCost, MapPurchaseCost;
        public int OnionSuccess, OnionFail, TuanSuccess, TuanFail, ElephantSuccess, ElephantFail;
        public Dictionary<string, int> Items = new();
        public Dictionary<string, TierStats> Tiers = new();
        public Dictionary<string, int> Floors = new();
        public double AccumSeconds;
        public bool TimerRunning;
        public DateTime SavedAt;
        public string RecruitmentText = "";
        public List<SiteTask> SiteHistory = new();
    }

    public SessionState ExportState() => new()
    {
        MapNum = MapNum, GreenMapNum = GreenMapNum, PortalNum = PortalNum, BottomNum = BottomNum, TempleNum = TempleNum, DoorNum = DoorNum,
        Gil = Gil, WorkMoney = WorkMoney, TeleportCost = TeleportCost, MapPurchaseCost = MapPurchaseCost,
        OnionSuccess = OnionSuccess, OnionFail = OnionFail, TuanSuccess = TuanSuccess, TuanFail = TuanFail,
        ElephantSuccess = ElephantSuccess, ElephantFail = ElephantFail,
        Items = Items, Tiers = Tiers, Floors = Floors,
        AccumSeconds = (_accum + (TimerRunning && _runStart.HasValue ? DateTime.Now - _runStart.Value : TimeSpan.Zero)).TotalSeconds,
        TimerRunning = TimerRunning,
        SavedAt = DateTime.Now,
        RecruitmentText = RecruitmentText,
        SiteHistory = _siteHistory.ToList(),
    };

    public void ImportState(SessionState s)
    {
        MapNum = s.MapNum; GreenMapNum = s.GreenMapNum; PortalNum = s.PortalNum; BottomNum = s.BottomNum; TempleNum = s.TempleNum; DoorNum = s.DoorNum;
        Gil = s.Gil; WorkMoney = s.WorkMoney; TeleportCost = s.TeleportCost; MapPurchaseCost = s.MapPurchaseCost;
        OnionSuccess = s.OnionSuccess; OnionFail = s.OnionFail; TuanSuccess = s.TuanSuccess; TuanFail = s.TuanFail;
        ElephantSuccess = s.ElephantSuccess; ElephantFail = s.ElephantFail;
        Items = s.Items ?? new(); Tiers = s.Tiers ?? new(); Floors = s.Floors ?? new();
        _accum = TimeSpan.FromSeconds(s.AccumSeconds);
        TimerRunning = s.TimerRunning;
        _runStart = s.TimerRunning ? DateTime.Now : null;
        RecruitmentText = s.RecruitmentText ?? "";
        // 恢复副本历史（本次选门记录逐层），更新/卸载重装后不丢失
        _siteHistory.Clear();
        if (s.SiteHistory != null)
            foreach (var t in s.SiteHistory)
                if (t != null) _siteHistory.Add(t);
        while (_siteHistory.Count > 50) _siteHistory.RemoveAt(_siteHistory.Count - 1);
    }
    #endregion

    #region 观测站对接（对齐 vault-collection-and-upload-spec）
    /// <summary>选门结算结果（取代 object 混用 bool/string，避免类型脆弱）</summary>
    public enum DoorResult
    {
        Pending = 0,
        Success = 1,
        Fail = 2,
        Unknown = 3,
    }

    [Serializable]
    public class SiteLayer
    {
        public int layer_num;
        public string? monster;
        public string? monster_id;
        public List<string> monsters = new();
        public List<object> special_monsters = new();
        public List<string> items = new();
        public string? chosen_door;
        public string? door_time;
        public DoorResult success;
        /// <summary>选门判定来源：roompair/glow/threshold/target/manual（溯源用）</summary>
        public string? door_source;
        public bool transform;
        public string? greed_item;
        public string? greed_result;
        public bool plate_opened;
        public string? plate_result;
        public string? plate_rule;
        /// <summary>本层转盘召唤结果（下级召唤等，逐层按副本记录）</summary>
        public string? plate_summon;
        /// <summary>本层开门结果网络包预测（true=成功 false=失败 null=无预测）</summary>
        public bool? forecast_gate;
        public bool cross_ok;
        public List<string> cross_issues = new();
        /// <summary>辅证差异提醒（不影响入队，仅展示/溯源）</summary>
        public List<string> cross_warnings = new();
        public List<string> dir_sources = new();
        public List<string> result_sources = new();
    }

    [Serializable]
    public class SiteTask
    {
        public string map_type = "";
        public string map_id = "";
        public string zone_name = "";
        public string mode = "door";
        public int door_count;
        public string? start_time;
        public string? end_time;
        public List<string> party_ids = new();
        public List<SiteLayer> layers = new();
        public string end_reason = "";
        public string source = "TreasureHunter";
        public string plugin_version = "";
        public string nickname = "";
        /// <summary>本张图序号（第几张图，deep_split 继承上一段）</summary>
        public int map_index;
    }

    private SiteTask? _siteTask;
    private SiteTask? _lastSiteTask;
    private readonly List<SiteTask> _siteHistory = new(); // 最多 50 次，最新在前
    private SiteLayer? _siteLayer;
    private bool _siteWaiting;
    private string? _siteGlow;
    private int _siteLayerNum;
    private readonly Dictionary<ulong, Vector3> _siteDoors = new();
    private DateTime _keyTime;
    private DateTime _choiceTime;
    private ulong _chosenEntity;
    private DateTime _armTime;
    private DateTime _flipTime = DateTime.MinValue;
    private DateTime? _failStart;
    private ulong _failedEntity;
    private int _trapCount;
    private DateTime _lastAdvanceTime = DateTime.MinValue;
    private readonly Dictionary<ulong, uint> _doorSig = new();
    private readonly HashSet<string> _dirSources = new();
    private readonly HashSet<string> _resSources = new();
    private int _chatOrdinal;
    private int _echoOrdinal;
    private int _hudOrdinal;
    private int _plateMagicCount;
    /// <summary>深层(G10_DEEP)中门 X 锚点：进入副本后由门候选动态铆钉，小于=左、大于=右</summary>
    private float? _deepMidX;
    /// <summary>副本序号计数器（第几张图，第一个副本=1，之后累加；deep_split 继承）</summary>
    private int _siteSeq;
    private bool _cofferOpened;
    private DateTime _layerStart = DateTime.Now;
    private string? _lastLootName;
    private DateTime _lastLootTime;

    /// <summary>全地图特殊怪内置表（站点 allowed_specials 会动态补充）</summary>
    private static readonly Dictionary<string, string[]> SpecialsByMap = new()
    {
        ["G8"] = new[] { "哥布林寻宝猎人", "强欲陷阱" },
        ["G10"] = new[] { "艾卜哈拉木", "运河王后", "鲶鱼精盗贼", "强欲陷阱", "运河洋葱", "运河番茄", "运河茄子", "运河蒜头" },
        ["G10_DEEP"] = new[] { "艾卜哈拉木", "运河王后", "鲶鱼精盗贼", "强欲陷阱", "运河洋葱", "运河番茄", "运河茄子", "运河蒜头" },
        ["G10_PLATE"] = new[] { "强欲陷阱", "金鲶", "神殿象魔", "神殿番茄", "神殿茄子", "神殿蒜头", "神殿洋葱", "神殿王后" },
        ["G12"] = new[] { "强欲陷阱" },
        ["G12_PLATE"] = new[] { "强欲陷阱", "宝库守护者", "神秘番茄", "神秘洋葱", "神秘蒜头", "神秘王后", "神秘茄子", "水妖魔术师" },
        ["G14"] = new[] { "强欲陷阱" },
        ["G15"] = new[] { "强欲陷阱", "育体吕萨", "育体王后", "育体番茄", "育体茄子", "育体洋葱", "育体拉姆帕斯" },
        ["G17"] = new[] { "强欲陷阱" },
        ["G18"] = new[] { "强欲陷阱", "金库守卫", "金库洋葱", "金库王后", "金库茄子", "金库蒜头", "金库番茄", "黄金猫" },
    };

    private HashSet<string> _specialWl = new() { "强欲陷阱" };

    public bool IsSpecialName(string n) => _specialWl.Contains(n);

    /// <summary>合并站点下发的特殊怪白名单（全地图通用）</summary>
    public void MergeSpecialWhitelist(IEnumerable<string> names)
    {
        foreach (var n in names) _specialWl.Add(n);
    }

    /// <summary>普通怪：全程收集（不受拿钥匙/等待选门限制）；代表怪=首个普通怪</summary>
    public void SiteMonsterAny(string n, ulong id)
    {
        SiteMonsterCore(n, id);
    }

    private void SiteMonsterCore(string n, ulong id)
    {
        if (_siteLayer == null) return;
        // 双重保险：特殊怪不计入普通怪列表
        if (_specialWl.Contains(n)) return;
        if (!_siteLayer.monsters.Contains(n)) _siteLayer.monsters.Add(n);
        if (_siteLayer.monster == null)
        {
            _siteLayer.monster = n;
            _siteLayer.monster_id = id == 0 ? null : ((uint)id).ToString("X8");
        }
    }

    public void SiteTransform()
    {
        if (_siteLayer != null) _siteLayer.transform = true;
    }

    public void NoteDir(string src) { if (!_dirSources.Contains(src)) _dirSources.Add(src); }
    public void NoteRes(string src) { if (!_resSources.Contains(src)) _resSources.Add(src); }
    public void SiteCoffer()
    {
        _cofferOpened = true;
        // 宝箱打开 = 开门成功佐证：结果未决时固定为成功（对照：陷阱强制传送固定为失败）
        if (_siteLayer != null && _siteLayer.success == DoorResult.Pending && _siteLayer.chosen_door != null)
        {
            _siteLayer.success = DoorResult.Success;
            NoteRes("coffer");
        }
    }
    public void SiteChatOrdinal(int n) => _chatOrdinal = n;

    /// <summary>层数提示（两种来源互相验证）：echo=默语频道，hud=任务情报/系统提示</summary>
    public void SiteLayerHint(int ordinal, string source)
    {
        if (source == "echo") _echoOrdinal = ordinal;
        else if (source == "hud") _hudOrdinal = ordinal;
        _chatOrdinal = ordinal; // 兼容旧单源逻辑
    }

    /// <summary>开门聊天=交叉校验/兜底：状态机已结算则忽略；冲突→unknown</summary>
    public void SiteDoorOpened(float px, float py, float pz)
    {
        if (_siteTask == null || _siteLayer == null) return;
        if ((DateTime.Now - _lastAdvanceTime).TotalSeconds < 3) return; // 状态机已先结算
        if (_siteLayer.success == DoorResult.Pending)
        {
            if (_siteWaiting && _siteDoors.Count > 0 && _siteLayer.chosen_door == null)
            {
                var p = new Vector3(px, py, pz);
                ulong nearest = 0; float nd = float.MaxValue;
                foreach (var kv in _siteDoors)
                {
                    var d = Vector3.Distance(kv.Value, p);
                    if (d < nd) { nd = d; nearest = kv.Key; }
                }
                string? dir = null; string src = "threshold";
                if (nearest != 0 && nd <= 2.0f)
                {
                    dir = DoorDir(nearest);
                    if (dir != null) src = "door-x";
                }
                if (dir == null && _siteGlow != null) { dir = _siteGlow; src = "glow"; }
                if (dir != null) SitePick(dir, src);
            }
            NoteDir("chat"); NoteRes("chat");
            AdvanceLayer(true);
        }
        else if (_siteLayer.success == DoorResult.Fail)
        {
            _siteLayer.success = DoorResult.Unknown;
            _siteLayer.door_source = (_siteLayer.door_source ?? "") + "|conflict";
        }
    }

    /// <summary>门状态翻转/消失=开门：精确到实体定方向与成功</summary>
    public void SiteDoorFlip(ulong id)
    {
        if (_siteTask == null || _siteLayer == null || _siteLayer.success != DoorResult.Pending) return;
        // 仅忽略「新空层」的旧门翻转（未选门且不在等待选门且无失败窗口）；选门后的翻转仍需处理
        if (!_siteWaiting && _siteLayer.chosen_door == null && _failStart == null) return;
        var dir = DoorDir(id);
        dir = NormalizeDoor(dir, id);
        if (_failStart != null)
        {
            if (id == _failedEntity) return; // 已失败的那扇再动不算
            AdvanceLayer(true, dir);        // 另一扇成功→取成功方向
            return;
        }
        // 门翻转=门被打开，但成功/失败需等陷阱(失败)或聊天(成功)或超时(默认成功)确认，不立即结算
        if (dir != null)
        {
            if (_siteLayer.chosen_door == null)
            {
                _siteLayer.chosen_door = dir;
                _siteLayer.door_source = "state";
            }
            _chosenEntity = id;
            _siteWaiting = false;
            _armTime = DateTime.Now;
            _choiceTime = DateTime.Now;
            if (_flipTime == DateTime.MinValue) _flipTime = DateTime.Now;
            NoteDir("state");
        }
    }

    /// <summary>选门后短窗内陷阱/战斗怪spawn=该扇失败信号</summary>
    public void SiteTrapSignal()
    {
        if (_siteLayer == null || _siteLayer.chosen_door == null || _siteLayer.success != DoorResult.Pending) return;
        var baseTime = _flipTime != DateTime.MinValue ? _flipTime : _armTime;
        if ((DateTime.Now - baseTime).TotalSeconds > 4) return;
        if (_failStart == null)
        {
            _failStart = DateTime.Now;
            _failedEntity = _chosenEntity;
            _trapCount = 1;
        }
        else
        {
            _trapCount++;
            var dir = _failedEntity != 0 ? DoorDir(_failedEntity) : _siteLayer.chosen_door;
            NoteRes("trap");
            AdvanceLayer(false, dir); // 两扇都失败→取第一扇失败方向
        }
    }

    /// <summary>开门失败：陷阱发动被强制传送出宝物库 → 本层结果固定为失败（不再进入下一层）</summary>
    public void SiteTrapForced()
    {
        if (_siteTask == null || _siteLayer == null) return;
        _siteLayer.success = DoorResult.Fail;
        if (_siteLayer.chosen_door == null && _chosenEntity != 0)
            _siteLayer.chosen_door = DoorDir(_chosenEntity);
        NoteRes("trap-force");
        ResolvePending(false);
        _siteWaiting = false;
        _siteGlow = null;
    }

    /// <summary>结算选门结果 + 重置门状态机；门图开门成功时自动换层(+1)</summary>
    private void AdvanceLayer(bool ok, string? dir = null)
    {
        if (_siteLayer == null) return;
        if (dir != null) _siteLayer.chosen_door = dir;
        if (_greedPending) { _siteLayer.greed_result = "fail"; _greedPending = false; }
        ResolvePending(ok);

        // 门图模式：开门成功 = 进入下一层（任务流状态机驱动，不依赖聊天关键词）
        if (ok && _siteTask?.mode == "door")
        {
            DoorNum++;
            CommitAndSwitchLayer(_siteLayerNum + 1);
            return;
        }

        ResetDoorStateMachine();
    }

    /// <summary>换层事件（Plugin.cs 订阅后做全量怪物快照，确保新层存量怪不遗漏）</summary>
    public event Action? LayerChanged;

    /// <summary>归档当前层并切换到新层</summary>
    private void CommitAndSwitchLayer(int newLayerNum)
    {
        if (_siteLayer != null && _siteTask != null)
            _siteTask.layers.Add(_siteLayer);
        _siteLayerNum = newLayerNum;
        _siteLayer = new SiteLayer { layer_num = newLayerNum };
        Events.Add(new TreasureEvent { Time = DateTime.Now, Type = TreasureEventType.FloorReached, Description = $"抵达第{newLayerNum}层" });
        ResetDoorStateMachine();
        LayerChanged?.Invoke();
    }

    /// <summary>重置门状态机（选门/陷阱/发光等临时状态）</summary>
    private void ResetDoorStateMachine()
    {
        _siteWaiting = false;
        _siteGlow = null;
        _siteDoors.Clear();
        _doorSig.Clear();
        _chosenEntity = 0;
        _failStart = null;
        _failedEntity = 0;
        _trapCount = 0;
        _flipTime = DateTime.MinValue;
        _lastAdvanceTime = DateTime.Now;
        _dirSources.Clear(); _resSources.Clear(); _chatOrdinal = 0; _echoOrdinal = 0; _hudOrdinal = 0; _cofferOpened = false;
        _layerStart = DateTime.Now;
    }

    /// <summary>门方向：按该扇门 X 坐标符号直判（X&lt;-10 左；-10..10 中；&gt;10 右）</summary>
    private static string? DoorDirByX(float x, float threshold)
    {
        if (x < -threshold) return "左";
        if (x > threshold) return "右";
        if (x >= -threshold && x <= threshold) return "中";
        return null;
    }

    /// <summary>单扇门方向：深层用进入副本时铆钉的中门 X 锚点(小于左/大于右)，其余按 X 阈值；回退同房间门对</summary>
    private string? DoorDir(ulong id)
    {
        if (_siteDoors.TryGetValue(id, out var v))
        {
            if (_siteTask?.map_id == "G10_DEEP" && _deepMidX.HasValue)
            {
                var mid = _deepMidX.Value;
                if (v.X < mid - 1.5f) return "左";
                if (v.X > mid + 1.5f) return "右";
                return "中";
            }
            var threshold = _siteTask?.map_id == "G10_DEEP" ? 21f : 10f;
            var d = DoorDirByX(v.X, threshold);
            if (d != null) return d;
        }
        return RoomPairDir(id);
    }

    /// <summary>同房间门对（兜底）：|ΔY|≤5 |ΔZ|≤12 |ΔX|≤80，X差1.5内同门；X最小左/最大右/中间中</summary>
    private string? RoomPairDir(ulong chosen)
    {
        if (!_siteDoors.TryGetValue(chosen, out var c)) return null;
        var group = _siteDoors.Values
            .Where(v => Math.Abs(v.Y - c.Y) <= 5 && Math.Abs(v.Z - c.Z) <= 12 && Math.Abs(v.X - c.X) <= 80)
            .Select(v => v.X).OrderBy(x => x).ToList();
        var merged = new List<float>();
        foreach (var x in group)
            if (merged.Count == 0 || x - merged[merged.Count - 1] > 1.5f) merged.Add(x);
        if (merged.Count < 2) return null;
        var cx = merged.FirstOrDefault(x => Math.Abs(x - c.X) <= 1.5f);
        var idx = merged.IndexOf(cx);
        if (idx < 0) return null;
        if (merged.Count == 2) return idx == 0 ? "左" : "右";
        return idx == 0 ? "左" : idx == merged.Count - 1 ? "右" : "中";
    }

    public void SiteSpecial(string n, ulong id)
    {
        if (_siteLayer == null) return;
        foreach (var o in _siteLayer.special_monsters)
        {
            if (o is not Dictionary<string, object> d) continue;
            if (!d.TryGetValue("name", out var nm) || nm as string != n) continue;
            // 防御：ids/count 可能因反序列化变为 List<long>/long，避免 InvalidCastException
            if (d.TryGetValue("ids", out var idsObj) && idsObj is List<ulong> ids && !ids.Contains(id))
                ids.Add(id);
            d["count"] = Convert.ToInt32(d["count"]) + 1;
            return;
        }
        _siteLayer.special_monsters.Add(new Dictionary<string, object>
        {
            ["name"] = n, ["ids"] = new List<ulong> { id }, ["count"] = 1,
        });
    }

    public void SiteDoorCandidate(ulong id, float x, float y, float z)
    {
        if (_siteLayer != null)
        {
            _siteDoors[id] = new Vector3(x, y, z);
            // 深层(G10_DEEP)：进入副本后首次集齐 3 扇门时，用中位 X 铆钉为中门锚点（小于=左，大于=右）
            if (_siteTask?.map_id == "G10_DEEP" && _deepMidX == null && _siteDoors.Count >= 3)
            {
                var xs = _siteDoors.Values.Select(v => v.X).OrderBy(x => x).ToList();
                _deepMidX = xs[xs.Count / 2];
            }
        }
    }

    /// <summary>门状态签名变化检测（Plugin 轮询调用）：返回是否翻转</summary>
    public bool SiteDoorSig(ulong id, uint sig)
    {
        // 层结算后不再检测；选门后仍需检测门翻转（不依赖 _siteWaiting）
        if (_siteLayer == null || _siteLayer.success != DoorResult.Pending) { _doorSig.Clear(); return false; }
        if (_doorSig.TryGetValue(id, out var old))
        {
            if (old != sig) { _doorSig[id] = sig; return true; }
            return false;
        }
        _doorSig[id] = sig;
        return false;
    }

    public void SiteDoorRemoved(ulong id)
    {
        if (_doorSig.Remove(id)) SiteDoorFlip(id);
    }

    /// <summary>玩家目标=门实体 → 按被选中门的 X 坐标符号判方向</summary>
    public void SiteDoorChosen(ulong id)
    {
        if (!_siteWaiting || _siteLayer == null) return;
        var dir = DoorDir(id);
        dir = NormalizeDoor(dir, id);
        if (dir != null) SitePick(dir, "target");
    }

    /// <summary>2门图不允许"中"；按门位X符号归左右</summary>
    private string? NormalizeDoor(string? dir, ulong id)
    {
        if (dir == "中" && _siteTask?.door_count == 2)
            dir = _siteDoors.TryGetValue(id, out var v) ? (v.X >= 0 ? "右" : "左") : null;
        return dir;
    }

    public bool SiteDoorWaiting => _siteWaiting && _siteLayer != null;
    /// <summary>当前任务层级（tier，如 绿图/G10/G12），仅用于 deep_split 等层级判断</summary>
    public string? SiteMapType => _siteTask?.map_type;
    /// <summary>当前任务地图 ID（如 G10_DEEP/G10_PLATE），站点 API 全部以此为准</summary>
    public string? SiteMapId => _siteTask?.map_id;

    /// <summary>更新当前任务队伍 ID（开始时快照 / 队伍变化同步）；无进行中任务则忽略</summary>
    public void SetPartyIds(List<string> ids)
    {
        if (_siteTask == null) return;
        if (!_siteTask.party_ids.SequenceEqual(ids))
            _siteTask.party_ids = ids;
    }

    private static string Iso() => DateTime.Now.ToString("yyyy-MM-ddTHH:mm:sszzz");

    public void SiteStart(string mapType, string mapId, string zone, string mode, int doorCount)
    {
        var isDeepSplit = _lastSiteTask != null && _lastSiteTask.map_id == "G10" && mapId == "G10_DEEP";
        var mapIndex = isDeepSplit && _lastSiteTask != null ? _lastSiteTask.map_index : ++_siteSeq;
        _siteTask = new SiteTask
        {
            map_type = mapType, map_id = mapId, zone_name = zone, mode = mode, door_count = doorCount,
            start_time = Iso(),
            map_index = mapIndex,
        };
        _specialWl = new HashSet<string> { "强欲陷阱" };
        if (SpecialsByMap.TryGetValue(mapId, out var sp)) foreach (var s in sp) _specialWl.Add(s);
        _siteLayerNum = 1;
        _siteLayer = new SiteLayer { layer_num = 1 };
        Events.Add(new TreasureEvent { Time = DateTime.Now, Type = TreasureEventType.FloorReached, Description = "抵达第1层" });
        _siteWaiting = false;
        _siteGlow = null;
        _flipTime = DateTime.MinValue;
        _deepMidX = null; // 深层中门锚点：进入副本时重置，随门候选动态铆钉
        _plateMagicCount = 0;
    }

    /// <summary>层→开放API地图注册表</summary>
    public static (string mapId, string zone, string mode, int doors)? MapRegistry(string tier, bool temple) => tier switch
    {
        "G8" => ("G8", "水城宝物库", "door", 2),
        "G10" => temple ? ("G10_PLATE", "运河宝物库神殿", "plate", 0) : ("G10", "运河宝物库", "door", 2),
        "绿图" => ("G10_DEEP", "运河宝物库深层", "door", 3),
        "G12" => temple ? ("G12_PLATE", "梦羽宝殿", "plate", 0) : ("G12", "梦羽宝境", "door", 2),
        "G14" => ("G14", "惊奇百宝城", "door", 2),
        "G17" => ("G17", "加加财富天坑", "door", 2),
        "G15" => ("G15", "厄尔庇斯育体宝殿", "plate", 0),
        "G18" => ("G18", "巡梦金库", "plate", 0),
        _ => null,
    };

    public void SiteKey()
    {
        if (_siteTask == null) return;
        if (_siteLayer == null)
        {
            _siteLayerNum = 1;
            _siteLayer = new SiteLayer { layer_num = 1 };
        }
        _siteWaiting = true;
        _keyTime = DateTime.Now;
        _siteLayer.door_time = Iso(); // 规范：door.time=拿钥匙时间
        _siteGlow = null;
        _siteDoors.Clear();
        _doorSig.Clear();
        _failStart = null;
        _failedEntity = 0;
        _trapCount = 0;
        _flipTime = DateTime.MinValue;
        _dirSources.Clear(); _resSources.Clear(); _chatOrdinal = 0; _echoOrdinal = 0; _hudOrdinal = 0; _cofferOpened = false;
        _layerStart = DateTime.Now;
    }

    /// <summary>状态机：钥匙60s未选门→chosen=null；选门30s无结果→unknown</summary>
    public void SiteTick(DateTime now)
    {
        if (_siteTask == null || _siteLayer == null) return;
        if (_siteWaiting && (now - _keyTime).TotalSeconds > 60)
        {
            _siteWaiting = false;
            _siteLayer.chosen_door = null;
            _siteLayer.success = DoorResult.Pending;
            _siteLayer.door_source = null;
        }
        else if (_failStart != null && (now - _failStart.Value).TotalSeconds > 35)
        {
            var dir = _failedEntity != 0 ? DoorDir(_failedEntity) : _siteLayer.chosen_door;
            NoteRes("timeout");
            AdvanceLayer(false, dir); // 35s 无另一扇成功→fail
        }
        else if (_failStart == null && _flipTime != DateTime.MinValue
                 && _siteLayer.chosen_door != null && _siteLayer.success == DoorResult.Pending
                 && (now - _flipTime).TotalSeconds > 4)
        {
            NoteRes("state-timeout");
            AdvanceLayer(true); // 门翻转后 4 秒无陷阱 → 成功
        }
        else if (_siteLayer.chosen_door != null && _siteLayer.success == DoorResult.Pending
                 && (now - _choiceTime).TotalSeconds > 30)
        {
            _siteLayer.success = DoorResult.Unknown;
            NoteRes("timeout");
        }
    }

    /// <summary>逐层战利品过滤器（由 Plugin.cs 注入，返回 true 表示该物品应记录）</summary>
    public Func<string, bool>? ItemFilter { get; set; }

    /// <summary>战利品：去私用符/数量后缀/黑名单/2.5s与层内去重；仅记录通过 ItemFilter 的物品</summary>
    public void SiteItem(string name)
    {
        if (_siteLayer == null) return;
        var clean = new string(name.Where(c => c < 0xE000 || c > 0xF8FF).ToArray()).Trim();
        clean = System.Text.RegularExpressions.Regex.Replace(clean, @"[×xX*＊]\d+$", "").Trim();
        if (clean.Length == 0) return;
        if (clean.Contains("魔晶石") || clean.Contains("之晶簇") || clean.Contains("之水晶") || clean.Contains("之碎晶")) return;
        // 只记录设置中勾选的特殊掉落物
        if (ItemFilter != null && !ItemFilter(clean)) return;
        if (clean == _lastLootName && (DateTime.Now - _lastLootTime).TotalSeconds < 2.5) return;
        _lastLootName = clean; _lastLootTime = DateTime.Now;
        if (_greedPending && _siteLayer.greed_item == null)
        {
            _siteLayer.greed_item = clean;
            _siteLayer.greed_result = "success";
            _greedPending = false;
        }
        if (!_siteLayer.items.Contains(clean)) _siteLayer.items.Add(clean);
    }

    private bool _greedPending;

    /// <summary>强欲陷阱发动：记特殊怪并等待强欲物品/结果</summary>
    public void SiteGreedTrigger()
    {
        SiteSpecial("强欲陷阱", 0);
        _greedPending = true;
    }

    public void SiteGreedResult(bool ok)
    {
        if (_siteLayer != null) _siteLayer.greed_result = ok ? "success" : "fail";
        _greedPending = false;
    }

    public void SiteGlow(string dir) => _siteGlow = dir;

    public void SitePick(string dir, string source = "manual")
    {
        if (!SiteDoorWaiting || _siteLayer == null) return;
        _siteLayer.chosen_door = dir;
        _siteLayer.door_source = source;
        _choiceTime = DateTime.Now;
        _armTime = DateTime.Now;
        NoteDir(source);
        _siteWaiting = false;
    }

    private DateTime _lastPlateAdvance = DateTime.MinValue;

    /// <summary>神殿：转盘结束 → 归档当前层，层号+1（任务流状态机驱动）</summary>
    public void SitePlateAdvance()
    {
        if (_siteTask?.mode != "plate") return;
        var now = DateTime.Now;
        if ((now - _lastPlateAdvance).TotalSeconds < 3) return; // 与 SitePlateOpen 去重
        _lastPlateAdvance = now;
        if (_siteLayer != null)
        {
            _siteLayer.plate_opened = true;
            ResolvePending(true);
        }
        CommitAndSwitchLayer(_siteLayerNum + 1);
    }

    /// <summary>神殿 fallback：「启动了召唤魔法阵」聊天关键词换层（TreasurePredictor 未启用时的兜底）</summary>
    public void SitePlateOpen()
    {
        if (_siteTask == null || _siteTask.mode != "plate") return;
        var now = DateTime.Now;
        if ((now - _lastPlateAdvance).TotalSeconds < 3) return; // 与 SitePlateAdvance 去重
        _lastPlateAdvance = now;
        if (_siteLayer != null && _siteLayer.plate_opened)
        {
            ResolvePending(true);
            CommitAndSwitchLayer(_siteLayerNum + 1);
        }
        if (_siteLayer == null) { _siteLayerNum = 1; _siteLayer = new SiteLayer { layer_num = 1 }; }
        _siteLayer.plate_opened = true;
    }

    /// <summary>记录当前层转盘召唤结果（逐层按副本记录）</summary>
    public void SiteSetSummon(string summon)
    {
        if (_siteLayer != null) _siteLayer.plate_summon = summon;
    }

    /// <summary>神殿召唤魔法阵启动（默语）：递增召唤次数，作为 echo 层数信号</summary>
    public void SitePlateMagic()
    {
        if (_siteTask?.mode != "plate") return;
        _plateMagicCount++;
        SiteLayerHint(_plateMagicCount, "echo");
    }

    /// <summary>记录当前层开门结果网络包预测（优先于状态机判定）</summary>
    public void SiteSetGateForecast(bool success)
    {
        if (_siteLayer == null) return;
        _siteLayer.forecast_gate = success;
        if (_siteLayer.success == DoorResult.Pending)
        {
            _siteLayer.success = success ? DoorResult.Success : DoorResult.Fail;
            NoteRes("forecast");
        }
    }

    private void ResolvePending(bool? ok)
    {
        if (_siteLayer != null)
        {
            // 主采信：已有选门/结果即记录；单源/层号/宝箱佐证差异仅提醒，不再一票否决
            var warnings = new List<string>();
            var issues = new List<string>();
            if (_siteLayer.chosen_door != null && _dirSources.Count < 2)
                warnings.Add("方向单源（已按主采信记录）");
            if ((_siteLayer.success == DoorResult.Success || _siteLayer.success == DoorResult.Fail)
                && _resSources.Count < 2)
                warnings.Add("结果单源（已按主采信记录）");
            if (_hudOrdinal != 0 && _echoOrdinal != 0 && _hudOrdinal != _echoOrdinal)
                warnings.Add($"层号两源冲突(情报{_hudOrdinal}/默语{_echoOrdinal})");
            var hint = _hudOrdinal != 0 ? _hudOrdinal : (_echoOrdinal != 0 ? _echoOrdinal : _chatOrdinal);
            if (hint != 0 && hint != _siteLayer.layer_num)
                warnings.Add($"层号不符(提示{hint})");
            if (_siteLayer.items.Count > 0 && !_cofferOpened)
                warnings.Add("物品无宝箱事件佐证（仍记录）");
            if ((DateTime.Now - _layerStart).TotalSeconds < 3)
                warnings.Add("层时长偏短");
            if (_siteLayer.success == DoorResult.Pending && _siteLayer.chosen_door != null
                && !ok.HasValue && _failStart == null)
                issues.Add("结果未决");
            _siteLayer.cross_issues = issues;
            _siteLayer.cross_warnings = warnings;
            _siteLayer.dir_sources = _dirSources.ToList();
            _siteLayer.result_sources = _resSources.ToList();
            if (_siteTask!.mode == "plate")
            {
                if (_siteLayer.plate_opened)
                {
                    if (_siteLayer.plate_result == null)
                        _siteLayer.plate_result = ok == true ? "success" : ok == false ? "fail" : "unknown";
                    // 同步 DoorResult，供逐层表"结果"栏显示（不再恒为"进行中"）
                    if (_siteLayer.success == DoorResult.Pending)
                        _siteLayer.success = ok == true ? DoorResult.Success : ok == false ? DoorResult.Fail : DoorResult.Unknown;
                }
                _siteLayer.cross_ok = _siteLayer.plate_opened;
                if (!_siteLayer.plate_opened)
                {
                    _siteLayer.cross_issues = new List<string> { "plate未开启" };
                    _siteLayer.cross_warnings = new List<string>();
                }
            }
            else
            {
                if (_siteLayer.chosen_door != null && _siteLayer.success == DoorResult.Pending)
                {
                    // 结果未决：有明确结算结果则采用；失败确认窗口内出本按 fail；否则 unknown
                    if (ok.HasValue) _siteLayer.success = ok.Value ? DoorResult.Success : DoorResult.Fail;
                    else if (_failStart != null) _siteLayer.success = DoorResult.Fail;
                    else _siteLayer.success = DoorResult.Unknown;
                }
                // 有门或有内容即可入本地记录/待传；真正空层仍丢弃
                _siteLayer.cross_ok = _siteLayer.chosen_door != null
                    || _siteLayer.monsters.Count > 0
                    || _siteLayer.special_monsters.Count > 0
                    || _siteLayer.items.Count > 0;
                if (!_siteLayer.cross_ok)
                    _siteLayer.cross_issues = new List<string> { "空层" };
            }
        }
        if (_siteLayer != null) _siteTask!.layers.Add(_siteLayer);
        _siteLayer = null;
    }

    public void SiteBottom() => ResolvePending(true);

    public SiteTask? SiteEnd(string reason)
    {
        if (_siteTask == null) return null;
        ResolvePending(reason == "bottom" ? true : (bool?)null);
        _siteTask.end_time = Iso();
        _siteTask.end_reason = reason;
        var t = _siteTask;
        _lastSiteTask = t;
        _siteTask = null;
        _siteLayer = null;
        _siteWaiting = false;
        // 保留最多 50 次副本记录，最新在前
        _siteHistory.Insert(0, t);
        while (_siteHistory.Count > 50) _siteHistory.RemoveAt(_siteHistory.Count - 1);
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
    MapUsed, PortalAppeared, ItemLooted, FloorReached,
    DutyStart, DutyEnd, BottomReached, BossDown
}

public class TreasureEvent
{
    public DateTime Time { get; set; }
    public TreasureEventType Type { get; set; }
    public string Description { get; set; } = "";
}
