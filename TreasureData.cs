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

    /// <summary>系统金（G，精确到个位，仅「获得了X金币」）</summary>
    public double Gil { get; set; }

    /// <summary>交易收钱（G，仅面对面交易「从对方那里收到了X金币」）</summary>
    public double WageIncome { get; set; }

    /// <summary>交易付钱 / 工资支出（G，仅面对面交易「向对方支付了X金币」）</summary>
    public double WorkMoney { get; set; }

    /// <summary>最近一次日志记录的支出时间（交易付钱/传送费），供买图余额检测避重</summary>
    public DateTime LastGilExpenseLogAt { get; private set; }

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
        Gil = 0; WageIncome = 0; WorkMoney = 0;
        TeleportCost = 0; MapPurchaseCost = 0;
        LastGilExpenseLogAt = DateTime.MinValue;
        Tiers.Clear(); Floors.Clear(); Items.Clear();
        OnionSuccess = OnionFail = TuanSuccess = TuanFail = ElephantSuccess = ElephantFail = 0;
        RecruitmentText = ""; RecruitmentLeader = "";
        CurrentDungeon = ""; CurrentTier = ""; CurrentIsTemple = false;
        ReachedBottom = ZpBossDown = XmBossDown = ElephantDown = false;
        CurrentDoorPath.Clear(); CurrentPortalFloors.Clear(); LayerRuns.Clear();
        _siteHistory.Clear(); _siteTask = null; _siteLayer = null; _lastSiteTask = null; _siteSeq = 0;
        _plateMagicCount = 0; _plateSwitchPending = false; _plateSignalAt = DateTime.MinValue; _platePendingLayer = 0; _nextLayerHint = 0; _lastPlateAdvance = DateTime.MinValue; _lastDoorHandAt = DateTime.MinValue;
        _chosenOrder.Clear(); _doorGroupSerial = 0; _doorDirMap.Clear(); _groupDoorIds.Clear(); _groupDoorX.Clear(); _groupDoorPos.Clear(); _siteKeyObtained = false; _playerPosValid = false;
        _summonOrder.Clear(); _gateOrder.Clear(); _gatePredictedIdx.Clear(); _lastSummonAt = DateTime.MinValue; _lastGateAt = DateTime.MinValue; _lastGateValue = false;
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

    /// <summary>记录系统金（「获得了X金币」，原始金币数，精确到个位）</summary>
    public void AddGil(double rawGil) => Gil += rawGil;
    /// <summary>记录面对面交易收钱（「从对方那里收到了X金币」）</summary>
    public void AddWageIncome(double rawGil) => WageIncome += rawGil;
    /// <summary>记录面对面交易付钱 / 工资支出（「向对方支付了X金币」）</summary>
    public void AddWorkMoney(double rawGil) { WorkMoney += rawGil; LastGilExpenseLogAt = DateTime.Now; }

    /// <summary>记录传送费 / 购买地图消耗（G）</summary>
    public void AddTeleportCost(double g) { TeleportCost += g; LastGilExpenseLogAt = DateTime.Now; }
    public void AddMapPurchaseCost(double g) => MapPurchaseCost += g;

    /// <summary>工资支出：直接取面对面交易付钱累计</summary>
    public double WageCost(Configuration cfg) => WorkMoney;

    /// <summary>选门位置记录1</summary>
    public void AddDoorPosition(string pos)
    {
        CurrentDoorPath.Add(pos switch { "一" => "1", "二" => "2", "三" => "3", _ => pos });
    }

    /// <summary>选门位置记录2：清零临时路径（路线改由任务结束时按逐层选门统一记录）</summary>
    public void FinalizeDoorPath()
    {
        CurrentDoorPath.Clear();
    }

    /// <summary>按一趟副本记录选门路线：第几图 + 时间 + 图名 + 逐层方向（如 左中左）</summary>
    private void RecordDoorRoute(SiteTask t)
    {
        if (t == null || t.mode != "door") return;
        var layers = t.layers.Where(l => l != null && l.layer_num >= 1).OrderBy(l => l.layer_num).ToList();
        if (layers.Count == 0) return;
        // 下了几层记几个：每层一位方向，未判定用？占位
        var dirs = string.Concat(layers.Select(l => l.chosen_door is "左" or "中" or "右" ? l.chosen_door : "？"));
        if (dirs.Length == 0) return;
        var key = string.IsNullOrEmpty(t.map_type) ? "G8" : t.map_type;
        var mapNo = t.map_index > 0 ? t.map_index : 1;
        var time = DateTime.Now.ToString("HH:mm");
        Tier(key).DoorRuns.Add($"{mapNo} {time} {dirs}");
    }

    /// <summary>选门→路线数字（左1中2右3）</summary>
    public static string DoorDigit(string? d) => d == "左" ? "1" : d == "中" ? "2" : d == "右" ? "3" : "";

    /// <summary>路线方向归一：旧数字 1/2/3 → 左/中/右，保留方向与占位符</summary>
    public static string NormalizeRouteDirs(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        var sb = new System.Text.StringBuilder();
        foreach (var ch in s)
        {
            switch (ch)
            {
                case '1': sb.Append('左'); break;
                case '2': sb.Append('中'); break;
                case '3': sb.Append('右'); break;
                case '左': case '中': case '右': case '？': case '?': case 'X': case 'x': sb.Append(ch == 'X' || ch == 'x' ? '？' : ch); break;
                default: break;
            }
        }
        return sb.ToString();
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

    /// <summary>单条路线显示：[第N图，时间]图名：方向（如 左中左）；兼容旧存档的 时间+数字 格式</summary>
    public static string FormatRun(string entry, int index, string mapName)
    {
        if (string.IsNullOrEmpty(entry)) return "";
        var sp = entry.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        string mapNo, time, dirs;
        if (sp.Length >= 3 && int.TryParse(sp[0], out _))
        {
            mapNo = sp[0];
            time = sp[1];
            dirs = string.Concat(sp.Skip(2));
        }
        else
        {
            mapNo = index.ToString();
            time = sp.Length >= 2 ? sp[0] : "";
            dirs = sp.Length >= 2 ? sp[1] : (sp.Length == 1 ? sp[0] : "");
        }
        dirs = NormalizeRouteDirs(dirs);
        var bracket = string.IsNullOrEmpty(time) ? $"[第{mapNo}图]" : $"[第{mapNo}图，{time}]";
        return $"{bracket}{mapName}：{dirs}";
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
                var inner = p.Substring(1, cb - 1).Trim();
                var rest = p.Substring(cb + 1);
                var colon = rest.IndexOfAny(new[] { ':', '：' });
                var map = colon > 0 ? rest.Substring(0, colon).Trim() : "";
                var body = colon > 0 ? rest.Substring(colon + 1) : rest;
                var dirs = NormalizeRouteDirs(body);
                string bracket;
                if (inner.StartsWith("第")) bracket = $"[{inner}]";
                else if (inner.Length > 0 && inner.Any(char.IsDigit) && !inner.Contains("图"))
                {
                    // 旧格式：序号 时间
                    var sp = inner.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    var tm = sp.Length >= 2 ? sp[1] : "";
                    bracket = string.IsNullOrEmpty(tm) ? $"[第{i + 1}图]" : $"[第{i + 1}图，{tm}]";
                }
                else bracket = string.IsNullOrEmpty(inner) ? $"[第{i + 1}图]" : $"[第{i + 1}图，{inner}]";
                outp.Add($"{bracket}{map}：{dirs}");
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

        // 记录本张图到达层数：若当前层为空（中途退出未进入），则减1
        if (_siteTask != null)
        {
            var reached = _siteLayerNum > 0 ? _siteLayerNum : 1;
            if (_siteLayer != null && _siteLayer.monsters.Count == 0
                && _siteLayer.special_monsters.Count == 0 && _siteLayer.items.Count == 0
                && reached > 1)
                reached--;
            LayerRuns.Add(reached);
        }

        var summary = $"完成地图数: {MapNum}　绿图: {GreenMapNum}　洞: {PortalNum}　底: {BottomNum}";
        Events.Add(new TreasureEvent { Time = DateTime.Now, Type = TreasureEventType.DutyEnd, Description = summary });

        CurrentDungeon = ""; CurrentTier = ""; CurrentIsTemple = false;
        return summary;
    }

    #region 盈亏
    public double CalculateRevenue(Configuration cfg) => TotalItemValue(cfg) + Gil + WageIncome;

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
        var seq = 0;
        foreach (var kv in Tiers)
        {
            foreach (var run in kv.Value.DoorRuns)
                routes.Add(FormatRun(run, ++seq, TierMapName(kv.Key)));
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
            WageIncome = WageIncome,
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
        public double Gil, WageIncome, WorkMoney, TeleportCost, MapPurchaseCost;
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
        Gil = Gil, WageIncome = WageIncome, WorkMoney = WorkMoney, TeleportCost = TeleportCost, MapPurchaseCost = MapPurchaseCost,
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
        Gil = s.Gil; WageIncome = s.WageIncome; WorkMoney = s.WorkMoney; TeleportCost = s.TeleportCost; MapPurchaseCost = s.MapPurchaseCost;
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
    private readonly Dictionary<ulong, string> _doorDirMap = new();
    private readonly List<string> _chosenOrder = new();
    private int _doorGroupSerial;
    private bool _siteKeyObtained;
    private readonly HashSet<ulong> _groupDoorIds = new();
    private readonly Dictionary<ulong, float> _groupDoorX = new();
    private readonly Dictionary<ulong, Vector3> _groupDoorPos = new();
    private int _nextLayerHint;
    private int _platePendingLayer;
    private Vector3 _playerPos;
    private bool _playerPosValid;

    /// <summary>每帧由 Plugin 更新玩家位置（用于「把手放到了门上」当帧判定最近门）</summary>
    public void UpdatePlayerPosition(float x, float y, float z) { _playerPos = new Vector3(x, y, z); _playerPosValid = true; }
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

    /// <summary>普通怪：全程收集；代表怪=首个普通怪；特殊怪自动过滤</summary>
    public void SiteMonsterAny(string n, ulong id)
    {
        if (_siteLayer == null || _specialWl.Contains(n)) return;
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

    /// <summary>层数提示：echo=默语，hud=任务情报/系统提示；门图刚切层且当前层尚空时自动校正层号；盘图待换层时校验目标层</summary>
    public void SiteLayerHint(int ordinal, string source)
    {
        if (source == "echo") _echoOrdinal = ordinal;
        else if (source == "hud") _hudOrdinal = ordinal;
        _chatOrdinal = ordinal; // 兼容旧单源逻辑
        if (ordinal < 1) return;
        if (_siteTask?.mode == "plate")
        {
            if (_plateSwitchPending) _platePendingLayer = ordinal;
            return;
        }
        if (_siteTask?.mode == "door" && _siteLayer != null && ordinal != _siteLayerNum
            && string.IsNullOrEmpty(_siteLayer.monster) && _siteLayer.special_monsters.Count == 0
            && _siteLayer.items.Count == 0 && _siteLayer.chosen_door == null)
        {
            _siteLayerNum = ordinal;
            _siteLayer.layer_num = ordinal;
        }
    }

    /// <summary>「打开了通往第X区的大门」：记录目标层号，换层时采用</summary>
    public void SiteNextLayerHint(int ordinal) { if (ordinal >= 1) _nextLayerHint = ordinal; }

    /// <summary>「打开了通往第X区的大门」= 本层开门成功并换层（实际换层信号）</summary>
    public void SiteDoorOpened(float px, float py, float pz)
    {
        if (_siteTask == null || _siteLayer == null) return;
        if (_siteTask.mode != "door") return;
        if ((DateTime.Now - _lastAdvanceTime).TotalSeconds < 3) return;
        if (_siteLayer.success == DoorResult.Pending)
        {
            if (_siteLayer.chosen_door == null && _siteDoors.Count > 0)
            {
                var p = new Vector3(px, py, pz);
                ulong nearest = 0; float nd = float.MaxValue;
                foreach (var kv in _siteDoors)
                {
                    var d = Vector3.Distance(kv.Value, p);
                    if (d < nd) { nd = d; nearest = kv.Key; }
                }
                string? dir = null; string src = "threshold";
                if (nearest != 0 && nd <= 4.0f)
                {
                    dir = DoorDir(nearest);
                    if (dir != null) { src = "door-x"; _chosenEntity = nearest; }
                }
                if (dir == null && _siteGlow != null) { dir = _siteGlow; src = "glow"; }
                if (dir != null) SitePick(dir, src);
            }
            SetGateJudgement(true); // 聊天「打开了通往…大门」= 开门成功
            NoteDir("chat"); NoteRes("chat");
        }
        else if (_siteLayer.success == DoorResult.Fail)
        {
            _siteLayer.success = DoorResult.Unknown;
            _siteLayer.door_source = (_siteLayer.door_source ?? "") + "|conflict";
        }
        // 门已打开：归档当前层并进入下一层（优先用「第X区」提示的层号）
        DoorNum++;
        SettleCurrentLayer(true);
        var nextNum = _nextLayerHint > 0 ? _nextLayerHint : _siteLayerNum + 1;
        if (nextNum <= _siteLayerNum) nextNum = _siteLayerNum + 1;
        _nextLayerHint = 0;
        CommitAndSwitchLayer(nextNum);
    }

    /// <summary>门状态翻转/消失=开门：精确到实体定方向（不驱动换层，换层由系统消息驱动）</summary>
    public void SiteDoorFlip(ulong id) => SiteDoorFlipCore(id, forced: false);

    /// <summary>门被玩家打开（IsTargetable 1→0）：强制处理</summary>
    public void SiteDoorFlipForced(ulong id) => SiteDoorFlipCore(id, forced: true);


    private void SiteDoorFlipCore(ulong id, bool forced)
    {
        if (_siteTask == null || _siteLayer == null || _siteLayer.success == DoorResult.Unknown) return;
        if (_siteTask.mode != "door") return;
        if (!forced && !_siteWaiting && _siteLayer.chosen_door == null && _failStart == null) return;
        var dir = DoorDir(id);
        dir = NormalizeDoor(dir, id);
        // 换层后旧门才变为不可交互：只记录到该门组对应层，不改当前新层
        if (_doorGroupSerial > 0 && _doorGroupSerial != _siteLayerNum)
        {
            if (dir != null) RecordChosenSequence(dir);
            _chosenEntity = id;
            _siteWaiting = false;
            return;
        }
        if (_failStart != null)
        {
            if (id == _failedEntity) return;
            // 另一扇门成功 → 记录最终选门方向并结算当前层为成功（不换层，等系统消息）
            if (dir != null && _siteLayer != null) { _siteLayer.chosen_door = dir; RecordChosenSequence(dir); }
            SetGateJudgement(true);
            SettleCurrentLayer(true);
            return;
        }
        if (dir != null)
        {
            if (_siteLayer.chosen_door == null)
            {
                _siteLayer.chosen_door = dir;
                _siteLayer.door_source = "state";
            }
            RecordChosenSequence(dir);
            _chosenEntity = id;
            _siteWaiting = false;
            _armTime = DateTime.Now;
            _choiceTime = DateTime.Now;
            if (_flipTime == DateTime.MinValue) _flipTime = DateTime.Now;
            NoteDir("state");
        }
    }

    /// <summary>选门后短窗内陷阱/战斗怪spawn=该扇失败信号（不驱动换层）</summary>
    public void SiteTrapSignal()
    {
        if (_siteLayer == null || _siteLayer.chosen_door == null || _siteLayer.success == DoorResult.Unknown) return;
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
            // 同一扇失败门会刷多只怪：只计数，不能把多只怪当成“两扇都失败”提前结算层
            _trapCount++;
            NoteRes("trap");
        }
    }

    /// <summary>开门失败：陷阱发动被强制传送出宝物库 → 本层结果固定为失败（不再进入下一层）</summary>
    public void SiteTrapForced()
    {
        if (_siteTask == null || _siteLayer == null) return;
        _siteLayer.success = DoorResult.Fail;
        if (_siteLayer.chosen_door == null && _chosenEntity != 0)
            _siteLayer.chosen_door = DoorDir(_chosenEntity);
        SetGateJudgement(false);
        NoteRes("trap-force");
        ResolvePending(false);
        _siteWaiting = false;
        _siteGlow = null;
    }

    /// <summary>结算当前层的选门结果（不换层，仅记录成功/失败）</summary>
    private void SettleCurrentLayer(bool? ok)
    {
        if (_siteLayer == null) return;
        if (_greedPending) { _siteLayer.greed_result = "fail"; _greedPending = false; }
        ResolvePending(ok);
    }

    /// <summary>换层事件（Plugin.cs 订阅后做全量怪物快照，确保新层存量怪不遗漏）</summary>
    public event Action? LayerChanged;

    /// <summary>归档当前层并切换到新层</summary>
    private void CommitAndSwitchLayer(int newLayerNum, bool discardCurrent = false)
    {
        if (!discardCurrent && _siteLayer != null && _siteTask != null)
            _siteTask.layers.Add(_siteLayer);
        _siteLayerNum = newLayerNum;
        _siteLayer = new SiteLayer { layer_num = newLayerNum };
        Events.Add(new TreasureEvent { Time = DateTime.Now, Type = TreasureEventType.FloorReached, Description = $"抵达第{newLayerNum}层" });
        ResetDoorStateMachine();
        ApplyPredictionSequences(); // 新层立即填入已检测到、属于该层的预测结果
        ApplyChosenSequences();     // 新层立即填入按门组顺序对应的选门方向
        LayerChanged?.Invoke();
    }

    /// <summary>重置门状态机（选门/陷阱/发光等临时状态）</summary>
    private void ResetDoorStateMachine()
    {
        _siteWaiting = false;
        _siteGlow = null;
        _siteDoors.Clear();
        _siteKeyObtained = false;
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

    // ════════════════════════════════════════════════════════════════
    // 层号切换：唯一由系统消息驱动
    // ════════════════════════════════════════════════════════════════

    /// <summary>
    /// 门图选门信号：「把手放到了门上！」
    /// 仅当帧按玩家位置判定当前门组最近门并写入选门序列；实际换层由「打开了通往第X区的大门」触发
    /// </summary>
    public void SiteDoorHandOnDoor()
    {
        if (_playerPosValid) SiteDoorHandOnDoor(_playerPos.X, _playerPos.Y, _playerPos.Z);
    }

    /// <summary>带触摸者坐标的门图选门判定：用实际触摸门的角色位置找当前门组最近门</summary>
    public void SiteDoorHandOnDoor(float px, float py, float pz)
    {
        if (_siteTask?.mode != "door") return;
        var now = DateTime.Now;
        if ((now - _lastDoorHandAt).TotalSeconds < 3) return; // 多通道重复信号去重
        _lastDoorHandAt = now;
        var handPos = new Vector3(px, py, pz);
        // 交互当帧按触摸者位置判定当前门组中最近的门（门间距~18m，交互距离~3m）
        if (_siteLayer != null && _siteLayer.chosen_door == null && _groupDoorPos.Count > 0)
        {
            ulong nearest = 0; float nd = float.MaxValue;
            foreach (var kv in _groupDoorPos)
            {
                var d = Vector3.Distance(kv.Value, handPos);
                if (d < nd) { nd = d; nearest = kv.Key; }
            }
            if (nearest != 0 && nd <= 8f && _doorDirMap.TryGetValue(nearest, out var ndir))
            {
                while (_chosenOrder.Count < _doorGroupSerial) _chosenOrder.Add("");
                if (_doorGroupSerial > 0) _chosenOrder[_doorGroupSerial - 1] = ndir;
                _siteLayer.chosen_door = ndir;
                _siteLayer.door_source = "near";
                _chosenEntity = nearest;
                ApplyChosenSequences();
            }
        }
        // 「把手放到了门上」只记录选门方向；真正换层由「打开了通往第X区的大门」触发
    }

    private DateTime _lastDoorHandAt = DateTime.MinValue;

    /// <summary>
    /// 神殿换层信号：「启动了召唤魔法阵！」
    /// 收到信号后延迟 5 秒执行换层（由 SiteTick 触发）；等待期间的重复信号忽略
    /// </summary>
    public void SitePlateMagicArray()
    {
        if (_siteTask?.mode != "plate") return;
        var now = DateTime.Now;
        if (_plateSwitchPending) return; // 已有待执行换层，忽略重复信号
        if ((now - _lastPlateAdvance).TotalSeconds < 3) return; // 换层后 3 秒内去重
        _plateSwitchPending = true;
        _plateSignalAt = now;
        _platePendingLayer = _hudOrdinal > 0 ? _hudOrdinal : 0;
    }

    /// <summary>实际执行盘图换层：L0→L1 丢弃 L0（不记录）；L1+ 归档当前层</summary>
    private void ApplyPlateMagicArray()
    {
        _plateMagicCount++;
        var hudTarget = _platePendingLayer;
        _platePendingLayer = 0;
        if (_siteLayerNum == 0)
        {
            if (_siteLayer != null) _siteLayer.plate_opened = true;
            var t1 = hudTarget >= 1 ? hudTarget : 1;
            CommitAndSwitchLayer(t1, discardCurrent: true);
        }
        else
        {
            if (_siteLayer != null)
            {
                _siteLayer.plate_opened = true;
                SettleCurrentLayer(true);
            }
            var target = hudTarget > _siteLayerNum ? hudTarget : _siteLayerNum + 1;
            CommitAndSwitchLayer(target);
        }
    }

    private DateTime _lastPlateAdvance = DateTime.MinValue;
    private DateTime _plateSignalAt = DateTime.MinValue;
    private bool _plateSwitchPending;
    /// <summary>盘图换层延迟（秒）：系统消息「启动了召唤魔法阵」后等待此时长再换层</summary>
    private const double PlateSwitchDelaySec = 5.0;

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
        // 优先：本次出现的可交互门组按 X 排序得到的左/中/右
        if (_doorDirMap.TryGetValue(id, out var gd)) return gd;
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
        if (_siteLayer == null) return;
        _siteDoors[id] = new Vector3(x, y, z);
        // 深层(G10_DEEP)：进入副本后首次集齐 3 扇门时，用中位 X 铆钉为中门锚点
        if (_siteTask?.map_id == "G10_DEEP" && _deepMidX == null && _siteDoors.Count >= 3)
        {
            var xs = _siteDoors.Values.Select(v => v.X).OrderBy(x => x).ToList();
            _deepMidX = xs[xs.Count / 2];
        }
    }

    /// <summary>门状态签名变化检测（Plugin 轮询调用）：返回是否翻转</summary>
    public bool SiteDoorSig(ulong id, uint sig)
    {
        if (_siteLayer == null || _siteLayer.success == DoorResult.Unknown) { _doorSig.Clear(); return false; }
        // 神殿模式不检测门状态（盘图换层由召唤魔法阵流程驱动）
        if (_siteTask?.mode != "door") return false;
        if (_doorSig.TryGetValue(id, out var old))
        {
            if (old != sig)
            {
                _doorSig[id] = sig;
                if (sig == 1) EnterDoorWaiting();
                return true;
            }
            return false;
        }
        _doorSig[id] = sig;
        // 门出生时就可能是可交互状态（不会经历 0→1 变化），首次看到可交互门也要进入等待选门
        if (sig == 1) EnterDoorWaiting();
        return false;
    }

    private void EnterDoorWaiting()
    {
        if (_siteLayer == null || _siteLayer.chosen_door != null) return;
        if (_siteWaiting) return;
        _siteWaiting = true;
        _keyTime = DateTime.Now;
        _siteLayer.door_time = Iso();
    }

    public void SiteDoorRemoved(ulong id)
    {
        if (_doorSig.Remove(id)) SiteDoorFlip(id);
    }

    /// <summary>多扇门同时消失时仅清理状态，不猜测被选中的门</summary>
    public void SiteDoorForget(ulong id)
    {
        _doorSig.Remove(id);
    }

    /// <summary>玩家目标=门实体 → 按被选中门的 X 坐标符号判方向</summary>
    public void SiteDoorChosen(ulong id)
    {
        if (!_siteWaiting || _siteLayer == null) return;
        var dir = DoorDir(id);
        dir = NormalizeDoor(dir, id);
        if (dir != null)
        {
            _chosenEntity = id;
            SitePick(dir, "target");
        }
    }

    /// <summary>2门图不允许"中"；按门位X符号归左右</summary>
    private string? NormalizeDoor(string? dir, ulong id)
    {
        if (dir == "中" && _siteTask?.door_count == 2)
            dir = _siteDoors.TryGetValue(id, out var v) ? (v.X >= 0 ? "右" : "左") : null;
        return dir;
    }

    public bool SiteDoorWaiting => _siteWaiting && _siteLayer != null;
    /// <summary>本层已检测到系统提示「获得了宝物库的钥匙。」</summary>
    public bool SiteKeyObtained => _siteKeyObtained;
    /// <summary>当前任务层级（tier，如 绿图/G10/G12），仅用于 deep_split 等层级判断</summary>
    public string? SiteMapType => _siteTask?.map_type;
    /// <summary>当前任务地图 ID（如 G10_DEEP/G10_PLATE），站点 API 全部以此为准</summary>
    public string? SiteMapId => _siteTask?.map_id;
    /// <summary>任务序号（每次 SiteStart 递增，用于按任务+层去重）</summary>
    public int SiteTaskSerial => _siteTaskSerial;
    private int _siteTaskSerial;

    private static readonly System.Text.RegularExpressions.Regex PartyIdRx =
        new("^[0-9A-Fa-f]{8}$", System.Text.RegularExpressions.RegexOptions.Compiled);

    /// <summary>队伍 ID 归一化：去空、校验8位十六进制、转大写、去重、最多8个、升序</summary>
    public static List<string> NormalizePartyIds(IEnumerable<string>? ids)
    {
        var list = new List<string>();
        if (ids == null) return list;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var raw in ids)
        {
            if (list.Count >= 8) break;
            var s = (raw ?? "").Trim();
            if (s.Length == 0 || !PartyIdRx.IsMatch(s)) continue;
            s = s.ToUpperInvariant();
            if (s == "00000000") continue; // 不提交占位 ID
            if (seen.Add(s)) list.Add(s);
        }
        list.Sort(StringComparer.Ordinal);
        return list;
    }

    /// <summary>当前队伍 ID 提供器（由 Plugin 注入，任务开始时立即快照）</summary>
    public Func<IEnumerable<string>>? PartyIdsProvider { get; set; }

    /// <summary>更新当前任务队伍 ID（开始时快照 / 队伍变化同步）；无进行中任务则忽略</summary>
    public void SetPartyIds(IEnumerable<string> ids)
    {
        if (_siteTask == null) return;
        var norm = NormalizePartyIds(ids);
        if (!_siteTask.party_ids.SequenceEqual(norm))
            _siteTask.party_ids = norm;
    }

    private static string Iso() => DateTime.Now.ToString("yyyy-MM-ddTHH:mm:sszzz");

    public void SiteStart(string mapType, string mapId, string zone, string mode, int doorCount)
    {
        _siteTaskSerial++;
        var isDeepSplit = _lastSiteTask != null && _lastSiteTask.map_id == "G10" && mapId == "G10_DEEP";
        var mapIndex = isDeepSplit && _lastSiteTask != null ? _lastSiteTask.map_index : ++_siteSeq;
        _siteTask = new SiteTask
        {
            map_type = mapType, map_id = mapId, zone_name = zone, mode = mode, door_count = doorCount,
            start_time = Iso(),
            map_index = mapIndex,
        };
        // 新任务队伍快照：只取当前队伍列表/自己 ID，不复用上一趟任务
        if (PartyIdsProvider != null)
            _siteTask.party_ids = NormalizePartyIds(PartyIdsProvider());
        _specialWl = new HashSet<string> { "强欲陷阱" };
        if (SpecialsByMap.TryGetValue(mapId, out var sp)) foreach (var s in sp) _specialWl.Add(s);
        // 门图进本=第1层；神殿进本=第0层（不记录，第1次召唤魔法阵后进入L1）
        _siteLayerNum = mode == "plate" ? 0 : 1;
        _siteLayer = new SiteLayer { layer_num = _siteLayerNum };
        Events.Add(new TreasureEvent { Time = DateTime.Now, Type = TreasureEventType.FloorReached, Description = $"抵达第{_siteLayerNum}层" });
        ResetDoorStateMachine();
        _deepMidX = null;
        _plateMagicCount = 0;
        _plateSwitchPending = false;
        _plateSignalAt = DateTime.MinValue;
        _platePendingLayer = 0;
        _nextLayerHint = 0;
        _lastPlateAdvance = DateTime.MinValue;
        _lastDoorHandAt = DateTime.MinValue;
        _chosenOrder.Clear();
        _doorGroupSerial = 0;
        _doorDirMap.Clear();
        _groupDoorIds.Clear();
        _groupDoorX.Clear();
        _siteKeyObtained = false;
        _summonOrder.Clear();
        _gateOrder.Clear();
        _gatePredictedIdx.Clear();
        _groupDoorPos.Clear();
        _lastSummonAt = DateTime.MinValue;
        _lastGateAt = DateTime.MinValue;
        _lastGateValue = false;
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

    /// <summary>钥匙信号（保留用于记录 door_time，不驱动换层）</summary>
    public void SiteKey()
    {
        if (_siteTask == null || _siteLayer == null) return;
        if (_siteKeyObtained) return; // 精确 ID 与聊天兜底去重
        _siteKeyObtained = true;
        _siteWaiting = true;
        _keyTime = DateTime.Now;
        _siteLayer.door_time = Iso();
    }

    /// <summary>状态机超时：钥匙60s未选门→chosen=null；选门30s无结果→unknown；盘图换层延迟执行</summary>
    public void SiteTick(DateTime now)
    {
        if (_siteTask == null) return;
        // 盘图：系统消息「启动了召唤魔法阵」+5s 后执行换层
        if (_siteTask.mode == "plate" && _plateSwitchPending && (now - _plateSignalAt).TotalSeconds >= PlateSwitchDelaySec)
        {
            _plateSwitchPending = false;
            _lastPlateAdvance = now;
            ApplyPlateMagicArray();
        }
        if (_siteLayer == null) return;
        if (_siteWaiting && (now - _keyTime).TotalSeconds > 60)
        {
            _siteWaiting = false;
            _siteLayer.chosen_door = null;
            _siteLayer.success = DoorResult.Pending;
            _siteLayer.door_source = null;
        }
        else if (_siteLayer.chosen_door != null && _siteLayer.success == DoorResult.Pending
                 && (now - _choiceTime).TotalSeconds > 30)
        {
            _siteLayer.success = DoorResult.Unknown;
            NoteRes("timeout");
        }
    }

    /// <summary>逐层战利品过滤器（由 Plugin.cs 注入，返回 true 表示该物品应记录；默认全部拒绝）</summary>
    public Func<string, bool> ItemFilter { get; set; } = _ => false;

    /// <summary>战利品：去私用符/数量后缀/黑名单/2.5s与层内去重；仅记录通过 ItemFilter 的物品</summary>
    public void SiteItem(string name)
    {
        if (_siteLayer == null) return;
        var clean = new string(name.Where(c => c < 0xE000 || c > 0xF8FF).ToArray()).Trim();
        clean = System.Text.RegularExpressions.Regex.Replace(clean, @"[×xX*＊]\d+$", "").Trim();
        if (clean.Length == 0) return;
        if (clean.Contains("魔晶石") || clean.Contains("之晶簇") || clean.Contains("之水晶") || clean.Contains("之碎晶")) return;
        // 只记录设置中勾选的特殊掉落物
        if (!ItemFilter(clean)) return;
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
        // 门组序号与当前层不一致（换层后旧门才开/迟到的开门提示）：只写入该门组对应层的选门序列，不污染当前新层
        if (_doorGroupSerial > 0 && _doorGroupSerial != _siteLayerNum)
        {
            while (_chosenOrder.Count < _doorGroupSerial) _chosenOrder.Add("");
            if (string.IsNullOrEmpty(_chosenOrder[_doorGroupSerial - 1])) _chosenOrder[_doorGroupSerial - 1] = dir;
            ApplyChosenSequences();
            _siteWaiting = false;
            return;
        }
        _siteLayer.chosen_door = dir;
        _siteLayer.door_source = source;
        _choiceTime = DateTime.Now;
        _armTime = DateTime.Now;
        NoteDir(source);
        _siteWaiting = false;
        RecordChosenSequence(dir);
    }

    // 本趟任务实预测结果检测顺序：按顺序从第1层往下填入（与当时所在层无关）
    private readonly List<string> _summonOrder = new();
    private readonly List<bool?> _gateOrder = new(); // 按检测顺序的开门结果：索引 i → 第 i+1 层
    private readonly HashSet<int> _gatePredictedIdx = new(); // 已由实预测写入的槽位（实预测优先）
    private DateTime _lastSummonAt = DateTime.MinValue;
    private DateTime _lastGateAt = DateTime.MinValue;
    private bool _lastGateValue;

    /// <summary>无实时预测时的开门判定兜底：按门组/检测顺序写入结果序列（第1个结果→第1层），不直接写当前层；实预测优先</summary>
    private void SetGateJudgement(bool opened)
    {
        if (_siteTask?.mode != "door") return;
        var idx = _doorGroupSerial > 0 ? _doorGroupSerial - 1 : Math.Max(0, _siteLayerNum - 1);
        if (idx < 0) return;
        while (_gateOrder.Count <= idx) _gateOrder.Add(null);
        if (_gatePredictedIdx.Contains(idx)) return; // 该槽位已有实预测结果
        _gateOrder[idx] = opened;
        ApplyPredictionSequences();
    }

    /// <summary>把选门方向按“可交互门组出现顺序”填入对应层（组1→第1层，组2→第2层…）</summary>
    private void ApplyChosenSequences()
    {
        if (_siteTask == null) return;
        var all = new List<SiteLayer>(_siteTask.layers);
        if (_siteLayer != null) all.Add(_siteLayer);
        foreach (var l in all)
        {
            if (l == null || l.layer_num < 1) continue;
            var i = l.layer_num - 1;
            if (i < _chosenOrder.Count && !string.IsNullOrEmpty(_chosenOrder[i]))
            {
                l.chosen_door = _chosenOrder[i];
                if (string.IsNullOrEmpty(l.door_source)) l.door_source = "state";
            }
        }
    }

    private void RecordChosenSequence(string dir)
    {
        if (_siteTask?.mode != "door") return;
        var g = _doorGroupSerial > 0 ? _doorGroupSerial : Math.Max(1, _siteLayerNum);
        while (_chosenOrder.Count < g) _chosenOrder.Add("");
        _chosenOrder[g - 1] = dir;
        ApplyChosenSequences();
    }

    /// <summary>每帧传入当前可交互的门：2门时 X最小=左/最大=右；3门时 X最小=左/中间=中/最大=右；首次形成门组时按组顺序编号</summary>
    public void SiteDoorGroupTargets(List<ulong> ids)
    {
        if (_siteTask?.mode != "door" || _siteLayer == null) return;
        if (ids == null || ids.Count == 0) return;
        var sorted = ids.Where(_siteDoors.ContainsKey).OrderBy(id => _siteDoors[id].X).ToList();
        if (sorted.Count < 2) return;
        // 新门组：出现与上一组不同的门 ObjectId（同层/换层后旧门仍可交互时不会重复计数）
        var isNewGroup = _groupDoorIds.Count == 0 || !sorted.Any(id => _groupDoorIds.Contains(id));
        if (isNewGroup)
        {
            _groupDoorIds.Clear();
            _groupDoorX.Clear();
            _groupDoorPos.Clear();
            foreach (var id in sorted)
            {
                _groupDoorIds.Add(id);
                _groupDoorX[id] = _siteDoors[id].X;
                _groupDoorPos[id] = _siteDoors[id];
            }
            _doorGroupSerial++;
            _doorDirMap.Clear();
            var gs = _groupDoorX.OrderBy(kv => kv.Value).Select(kv => kv.Key).ToList();
            if (gs.Count == 2) { _doorDirMap[gs[0]] = "左"; _doorDirMap[gs[1]] = "右"; }
            else
            {
                _doorDirMap[gs[0]] = "左";
                for (int i = 1; i < gs.Count - 1; i++) _doorDirMap[gs[i]] = "中";
                _doorDirMap[gs[^1]] = "右";
            }
        }
        else
        {
            foreach (var id in sorted)
                if (!_groupDoorX.ContainsKey(id))
                {
                    _groupDoorX[id] = _siteDoors[id].X;
                    _groupDoorIds.Add(id);
                }
        }
        EnterDoorWaiting();
    }

    /// <summary>按检测顺序把转盘结果/开门结果填入各层：索引 i → 第 i+1 层</summary>
    private void ApplyPredictionSequences()
    {
        if (_siteTask == null) return;
        var all = new List<SiteLayer>(_siteTask.layers);
        if (_siteLayer != null) all.Add(_siteLayer);
        foreach (var l in all)
        {
            if (l == null || l.layer_num < 1) continue;
            var i = l.layer_num - 1;
            if (i < _summonOrder.Count) l.plate_summon = _summonOrder[i];
            if (i < _gateOrder.Count && _gateOrder[i].HasValue) l.forecast_gate = _gateOrder[i];
        }
    }

    /// <summary>合法的转盘召唤结果（含 G18 巡梦金库对应的召唤名）</summary>
    private static readonly HashSet<string> SummonResults = new()
    {
        "下级召唤", "中级召唤", "上级召唤", "特殊召唤", "召唤失败", "召唤式变动",
        "小梦怡情", "中梦悦性", "大梦安神", "奇梦抚心",
    };

    /// <summary>记录转盘召唤结果（实预测：网络包；聊天文本仅兜底）；按进本后检测顺序排入并从第1层往下填</summary>
    public void SiteSetSummon(string summon, bool predicted = false)
    {
        if (_siteTask == null || string.IsNullOrEmpty(summon)) return;
        if (!SummonResults.Contains(summon)) return; // 只接受真正的召唤结果，忽略结束/变动等其它信号
        var now = DateTime.Now;
        if (_summonOrder.Count > 0 && (now - _lastSummonAt).TotalSeconds < 5)
        {
            // 同一次转盘过程内的重复/滚动信号（聊天文本、网络包）：以最新结果为准覆盖最后一个槽位，不新增层
            _summonOrder[_summonOrder.Count - 1] = summon;
            _lastSummonAt = now;
            ApplyPredictionSequences();
            return;
        }
        _lastSummonAt = now;
        _summonOrder.Add(summon);
        ApplyPredictionSequences();
    }

    /// <summary>神殿召唤魔法阵启动：递增召唤次数，用于交叉验证</summary>
    public void SitePlateMagic()
    {
        if (_siteTask?.mode != "plate") return;
        _plateMagicCount++;
        SiteLayerHint(_plateMagicCount, "echo");
    }

    /// <summary>记录开门结果网络包预测（优先于状态机判定）；预测结果按检测顺序从第1层往下填</summary>
    public void SiteSetGateForecast(bool success)
    {
        if (_siteTask == null) return;
        // 预测结果属于当前门组对应的层；只有在当前层就是该门组层时才同步 success
        if (_siteLayer != null && _siteLayer.success == DoorResult.Pending
            && (_doorGroupSerial == 0 || _doorGroupSerial == _siteLayerNum))
        {
            _siteLayer.success = success ? DoorResult.Success : DoorResult.Fail;
            NoteRes("forecast");
        }
        var now = DateTime.Now;
        if (!(success == _lastGateValue && (now - _lastGateAt).TotalSeconds < 3))
        {
            _lastGateValue = success;
            _lastGateAt = now;
            // 按检测顺序写入结果序列（优先按当前可交互门组序号定位槽位）
            var idx = _doorGroupSerial > 0 ? _doorGroupSerial - 1 : _gateOrder.Count;
            while (_gateOrder.Count <= idx) _gateOrder.Add(null);
            _gateOrder[idx] = success;
            _gatePredictedIdx.Add(idx);
        }
        ApplyPredictionSequences();
    }

    private void ResolvePending(bool? ok)
    {
        ApplyPredictionSequences(); // 归档前把按检测顺序排好的预测结果填入当前层
        ApplyChosenSequences();     // 归档前把按门组顺序排好的选门方向填入当前层
        if (_siteLayer != null && _siteTask!.mode == "plate")
        {
            // 盘图：不做交叉验证；任务失败/任务结束时的当前层也正常归档进表（L0 除外）
            _siteLayer.cross_issues = new List<string>();
            _siteLayer.cross_warnings = new List<string>();
            _siteLayer.dir_sources = new List<string>();
            _siteLayer.result_sources = new List<string>();
            if (_siteLayer.plate_opened && _siteLayer.plate_result == null)
                _siteLayer.plate_result = ok == true ? "success" : ok == false ? "fail" : "unknown";
            if (_siteLayer.success == DoorResult.Pending)
                _siteLayer.success = ok == true ? DoorResult.Success : ok == false ? DoorResult.Fail : DoorResult.Unknown;
            if (_siteLayer.layer_num == 0)
            {
                // 进本初始 L0：不记录、不进表
                _siteLayer = null;
                return;
            }
            _siteLayer.cross_ok = true;
        }
        else if (_siteLayer != null)
        {
            // 门图交叉验证：已有选门/结果即记录；单源/层号/宝箱佐证差异仅提醒，不再一票否决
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
            // 无实时预测时的最终判定：确认开门成功记成功；有选门但层结束时仍未成功（含未进动画无预测、非强制传送的失败）记失败
            if (!_siteLayer.forecast_gate.HasValue)
            {
                if (_siteLayer.success == DoorResult.Success) SetGateJudgement(true);
                else if (_siteLayer.chosen_door != null && _siteLayer.layer_num >= 1) SetGateJudgement(false);
            }
        }
        // 空层不进入记录（如任务结束前多触发一次换层信号产生的空白层）
        if (_siteLayer != null && _siteLayer.cross_ok) _siteTask!.layers.Add(_siteLayer);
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
        RecordDoorRoute(t);
        _siteWaiting = false;
        _plateSwitchPending = false;
        _platePendingLayer = 0;
        _nextLayerHint = 0;
        _chosenOrder.Clear();
        _doorGroupSerial = 0;
        _doorDirMap.Clear();
        _groupDoorIds.Clear();
        _groupDoorX.Clear();
        _groupDoorPos.Clear();
        _siteKeyObtained = false;
        _summonOrder.Clear();
        _gateOrder.Clear();
        _gatePredictedIdx.Clear();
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
