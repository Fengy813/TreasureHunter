using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Dalamud.Game.Chat;
using Dalamud.Game.Text;
using Dalamud.Plugin.Services;

namespace TreasureHunter;

/// <summary>
/// 聊天日志解析器 - 正则状态机识别挖宝事件
/// 同时订阅 ChatMessage（玩家/队伍/默语）和 LogMessage（系统消息，用 LogMessageId 精确匹配）
/// </summary>
public class LogParser : IDisposable
{
    private readonly IChatGui _chatGui;
    private readonly Configuration _config;
    private readonly TreasureData _data;

    // LogMessage IDs（已知精确 ID，优先匹配）
    private const uint LogIdPlateMagic = 3768;   // "启动了召唤魔法阵"（实测确认）
    private const uint LogIdKey = 2031;          // "获得了宝物库的钥匙。"
    private const uint LogIdHandOnDoor = 6997;   // "{玩家名}把手放到了门上！"
    private const uint LogIdDoorOpened = 6998;   // "打开了通往第X区的大门！"

    /// <summary>需要默语输出的提示</summary>
    public event Action<string>? Echo;
    /// <summary>查询触发（channel: e/p）</summary>
    public event Action<string>? Query;
    /// <summary>重置完成</summary>
    public event Action? ResetDone;
    /// <summary>手动重置请求（需二次确认）</summary>
    public event Action? ResetRequested;
    /// <summary>队聊/默语「选门」关键词请求骰子</summary>
    public event Action<int>? DiceRequested;
    /// <summary>副本任务完成（本地待传队列）</summary>
    public event Action<TreasureData.SiteTask>? SiteTaskCompleted;
    /// <summary>进入挖宝副本（SiteStart 完成）</summary>
    public event Action? SiteStarted;
    /// <summary>开门瞬间（供最近门候选判定方向）</summary>
    public event Action? DoorOpened;
    /// <summary>把手放到门上：参数为实际触摸门的角色名（供按该角色位置判定门）</summary>
    public event Action<string>? DoorHandActor;
    /// <summary>开启宝箱（供自动小队播报）</summary>
    public event Action? CofferOpened;
    /// <summary>门发光</summary>
    public event Action<string>? DoorGlow;
    /// <summary>roll点提醒</summary>
    public event Action? RollReminder;
    /// <summary>出洞计图</summary>
    public event Action<string>? DutyEnd;

    private DateTime _lastRollRemind = DateTime.MinValue;

    #region 正则（聊天日志）
    // 手动重置
    private static readonly Regex ManualReset = new(@"^(挖宝|手动|金币)重置$", RegexOptions.Compiled);
    // 手动设置地图数
    private static readonly Regex MapAdjust = new(@"^地图(?<op>[+\-*])(?<n>\d{0,3})$", RegexOptions.Compiled);
    private static readonly Regex MapSet = new(@"^地图(?<n>\d{1,3})$", RegexOptions.Compiled);
    // 手动设置招募内容
    private static readonly Regex RecruitSet = new(@"^招募(内容)?(：|:| )(?<text>.*)$", RegexOptions.Compiled);
    // 查询
    private static readonly Regex QueryCmd = new(@"^((挖宝|掉落|寻宝)(查询|统计)|(查询|统计)(挖宝|掉落|寻宝))$", RegexOptions.Compiled);
    // 记录交易收钱（对方给钱给我 → 收入）
    private static readonly Regex WageReceived = new(@"^从对方那里收到了(?<g>[\d,]+)金币。$", RegexOptions.Compiled);
    // 记录交易付钱（我给对方钱 → 工资支出）
    private static readonly Regex WagePaid = new(@"^向对方支付了(?<g>[\d,]+)金币。$", RegexOptions.Compiled);
    // 记录金币
    private static readonly Regex GilReceived = new(@"^获得了(?<g>[\d,]+)金币。$", RegexOptions.Compiled);
    // 传送费消耗（两种常见句式）
    private static readonly Regex TeleportFee = new(@"^(支付了(?<g>[\d,]+)金币的传送费|传送费(?<g>[\d,]+)金币已支付)。$", RegexOptions.Compiled);
    // 选门骰子关键词
    private static readonly Regex DiceCmd = new(@"^选门(3|三选一)?$", RegexOptions.Compiled);
    // 观测站采集关键词
    private static readonly Regex SiteKeyRx = new(@"获得了宝物库的钥匙", RegexOptions.Compiled);
    private static readonly Regex SiteItemRx = new(@"获得了新的战利品(.+?)。", RegexOptions.Compiled);
    // 可 roll 点物品：掷骰公告
    private static readonly Regex GreedRx = new(@"强欲陷阱发动了", RegexOptions.Compiled);
    private static readonly Regex GreedBoomRx = new(@"强欲陷阱.*爆炸|陷阱爆炸了", RegexOptions.Compiled);
    private static readonly Regex TrapForceRx = new(@"陷阱发动.*被强制传送出宝物库", RegexOptions.Compiled);
    private static readonly Regex PlateMagicRx = new(@"启动了召唤魔法阵", RegexOptions.Compiled);
    private static readonly Regex HandOnDoorRx = new(@"把手放到了门上", RegexOptions.Compiled);
    private static readonly Regex PlateSummonNumRx = new(@"第\s*([一二三四五六七\d]+)\s*/\s*5\s*召唤", RegexOptions.Compiled);
    private static readonly Regex CofferRx = new(@"开启了宝箱|宝箱被打开了", RegexOptions.Compiled);
    private static readonly Regex LayerCountdownRx = new(@"距离?第(?<ord>[一二三四五六七八九十\d]+)闸区(?:被)?封锁还有", RegexOptions.Compiled);
    private static readonly Regex AreaLockedRx = new(@"第(?<ord>[一二三四五六七八九十\d]+)闸区已被封锁", RegexOptions.Compiled);
    private static readonly Regex AreaUnlockedRx = new(@"第(?<ord>[一二三四五六七八九十\d]+)闸区的封锁解除了", RegexOptions.Compiled);
    private static readonly Regex SiteGlowRx = new(@"(左侧|右侧|中间|中央)的门发光了", RegexOptions.Compiled);
    // 掉落内核
    private static readonly Regex ItemLoot = new(@"^(?<name>[^:]*?)获得了[“「](?<item>.+?)[”」]×?(?<count>\d{1,4})?。$", RegexOptions.Compiled);
    // 地图数 / 各层地图数
    private static readonly Regex MapDone = new(@"^将陷阱引来的魔物全部打倒了！$", RegexOptions.Compiled);
    // 启动 / 神殿数量 / 4.1绿图
    private static readonly Regex DutyStart = new(@"^“(?<name>.+?)”任务开始。$", RegexOptions.Compiled);
    // 出洞计图 / 失败记录
    private static readonly Regex DutyEndRe = new(@"^“(?<name>.+?)”任务结束了。$", RegexOptions.Compiled);
    // 魔纹
    private static readonly Regex Portal = new(@"^通往宝物库的传送魔纹出现了！$", RegexOptions.Compiled);
    // 最终区
    private static readonly Regex FinalUnlock = new(@"^(最终区|最终闸区)的封锁解除了……$", RegexOptions.Compiled);
    // 选门位置记录1 / 门图层号（打开了通往第N区的大门）
    private static readonly Regex DoorPos = new(@"^(打开了通往|距)第(?<pos>[^闸]+?)闸?区(的大门！|被封锁还有)", RegexOptions.Compiled);
    // 全神殿计算 / 2.层数记录
    private static readonly Regex FloorRitual = new(@"(发动了)?(?<yishi>下级召唤|小梦怡情|中级召唤|中梦悦性|上级召唤|大梦安神|召唤式变动|特殊召唤|奇梦抚心|召唤失败)(，|！)", RegexOptions.Compiled);
    // 各层下底boss
    private static readonly Regex BossDown = new(@"将(?<boss>.+?)打倒了。", RegexOptions.Compiled);
    // 招募进组重置
    private static readonly Regex JoinRecruit = new(@"^加入了(?<leader>.{1,10})组建的“(?<text>.*)”(队伍|队员招募用的团队[ABC]队伍)。$", RegexOptions.Compiled);
    // 自开招募重置
    private static readonly Regex SelfRecruit = new(@"^开始招募队员。$", RegexOptions.Compiled);
    // 加入小队重置
    private static readonly Regex JoinParty = new(@"^加入了(?<leader>.{1,10})的小队。$", RegexOptions.Compiled);
    // roll提醒
    private static readonly Regex RollHint = new(@"^(好像还有没拿走的财宝……|无法执行，尚未完成分配。)$", RegexOptions.Compiled);
    // 门发光
    private static readonly Regex DoorGlowRe = new(@"(?<door>.+?)的门发光了", RegexOptions.Compiled);
    #endregion

    #region 副本名 -> (层, 是否神殿)
    private static readonly Dictionary<string, (string tier, bool temple)> DungeonMap = new()
    {
        { "水城宝物库", ("G8", false) },
        { "运河宝物库", ("G10", false) },
        { "运河宝物库神殿", ("G10", true) },
        { "运河宝物库深层", ("绿图", false) },
        { "梦羽宝境", ("G12", false) },
        { "梦羽宝殿", ("G12", true) },
        { "惊奇百宝城", ("G14", false) },
        { "厄尔庇斯育体宝殿", ("G15", true) },
        { "加加财富天坑", ("G17", false) },
        { "巡梦金库", ("G18", true) },
    };
    #endregion

    #region boss -> (层, 是否转盘, 是否大象)
    private static readonly Dictionary<string, (string tier, bool zp, bool elephant)> BossMap = new()
    {
        { "运河焰兽", ("G10", false, false) },
        { "运河冰兽", ("G10", false, false) },
        { "运河风兽", ("G10", false, false) },
        { "运河雷兽", ("G10", false, false) },
        { "神殿曼提克", ("G10", true, false) },
        { "神殿变种龙", ("G10", true, false) },
        { "神殿阿班达", ("G10", true, false) },
        { "视财如命 代恩·奥瑟", ("G12", true, false) },
        { "歌利亚", ("G12", false, false) },
        { "亚利几诺", ("G12", false, false) },
        { "幸运面像", ("G14", false, false) },
        { "幸运斯芬克斯", ("G14", false, false) },
        { "纳西索斯", ("G15", true, false) },
        { "法厄同", ("G15", true, false) },
        { "希波墨涅斯", ("G15", true, false) },
        { "莽撞亚波伦", ("G17", false, false) },
        { "黄金蜕皮蜥", ("G17", false, false) },
        { "雷电之魂", ("G18", true, false) },
        { "移动要塞", ("G18", true, false) },
        { "六足炮台", ("G18", true, false) },
        { "艾拉瓦塔", ("绿图", true, true) },
    };
    #endregion

    #region 仪式 -> 层数分类
    private static readonly Dictionary<string, string> FloorMap = new()
    {
        { "下级召唤", "下/小梦" }, { "小梦怡情", "下/小梦" },
        { "中级召唤", "中/中梦" }, { "中梦悦性", "中/中梦" },
        { "上级召唤", "上/大梦" }, { "大梦安神", "上/大梦" },
        { "召唤式变动", "变动" },
        { "特殊召唤", "特/奇梦" }, { "奇梦抚心", "特/奇梦" },
    };
    #endregion

    public LogParser(IChatGui chatGui, Configuration config, TreasureData data, string configDir)
    {
        _chatGui = chatGui;
        _config = config;
        _data = data;
        _chatGui.ChatMessage += OnChatMessage;
        _chatGui.LogMessage += OnLogMessage;
    }

    /// <summary>系统消息（LogMessage sheet）：ID 精确匹配 + 文本兜底匹配</summary>
    private void OnLogMessage(ILogMessage message)
    {
        if (!_config.EnableAutoDetect) return;

        // 精确 ID 匹配（快速路径，实测确认）
        if (message.LogMessageId == LogIdPlateMagic)
        {
            _data.SitePlateMagicArray();
            return;
        }
        if (message.LogMessageId == LogIdHandOnDoor)
        {
            var actor = "";
            try
            {
                var txt = message.FormatLogMessageForDebugging().ToString();
                var idx = txt.IndexOf("把手放到了门上");
                if (idx > 0) actor = txt.Substring(0, idx).Trim();
            }
            catch { }
            DoorHandActor?.Invoke(actor);
            return;
        }
        if (message.LogMessageId == LogIdKey)
        {
            _data.SiteKey();
            return;
        }
        if (message.LogMessageId == LogIdDoorOpened)
        {
            DoorOpened?.Invoke();
            return;
        }

        // 不再调用 FormatLogMessageForDebugging 做文本兜底：只用实测精确 ID；聊天/系统消息通道的正则保留为兜底
    }

    private void OnChatMessage(IHandleableChatMessage message)
    {
        if (!_config.EnableAutoDetect) return;

        var text = message.Message.TextValue;
        if (string.IsNullOrEmpty(text)) return;

        bool isEcho = message.LogKind == XivChatType.Echo;
        bool isParty = message.LogKind == XivChatType.Party;
        bool isHud = message.LogKind == XivChatType.SystemMessage || message.LogKind == XivChatType.Progress;
        ProcessMessage(text.Trim(), isEcho, isParty, isHud);
    }

    public void ProcessMessage(string text, bool isEcho, bool isParty, bool isHud = false)
    {
        // ---- 默语手动命令 (0038) ----
        if (isEcho)
        {
            if (ManualReset.IsMatch(text))
            {
                ResetRequested?.Invoke();
                return;
            }
            var ma = MapAdjust.Match(text);
            if (ma.Success)
            {
                int.TryParse(ma.Groups["n"].Value, out var n);
                _data.AdjustMaps(ma.Groups["op"].Value[0], n);
                Echo?.Invoke($"当前地图数: {_data.MapNum}");
                return;
            }
            var ms = MapSet.Match(text);
            if (ms.Success)
            {
                _data.AdjustMaps('=', int.Parse(ms.Groups["n"].Value));
                Echo?.Invoke($"当前地图数: {_data.MapNum}");
                return;
            }
            var rs = RecruitSet.Match(text);
            if (rs.Success)
            {
                _data.RecruitmentText = rs.Groups["text"].Value;
                Echo?.Invoke($"当前招募内容: {_data.RecruitmentText}");
                return;
            }
            if (QueryCmd.IsMatch(text))
            {
                Query?.Invoke("e");
                return;
            }
        }

        // ---- 小队查询 (000E) ----
        if (isParty && QueryCmd.IsMatch(text))
        {
            Query?.Invoke("p");
            return;
        }

        // ---- 选门骰子关键词（队聊/默语） ----
        if ((isEcho || isParty) && DiceCmd.IsMatch(text))
        {
            DiceRequested?.Invoke(text.Contains('3') || text.Contains("三") ? 3 : 2);
            return;
        }

        // ---- 记录交易收钱（对方给钱给我 → 记为交易收钱，不计入系统金）----
        var wage = WageReceived.Match(text);
        if (wage.Success)
        {
            _data.AddWageIncome(ParseGil(wage.Groups["g"].Value));
            return;
        }

        // ---- 记录交易付钱（我给对方钱 → 记为工资支出）----
        var wagePay = WagePaid.Match(text);
        if (wagePay.Success)
        {
            _data.AddWorkMoney(ParseGil(wagePay.Groups["g"].Value));
            return;
        }

        // ---- 记录金币 ----
        var gil = GilReceived.Match(text);
        if (gil.Success)
        {
            _data.AddGil(ParseGil(gil.Groups["g"].Value));
            return;
        }

        // ---- 传送费消耗 ----
        var tp = TeleportFee.Match(text);
        if (tp.Success)
        {
            _data.AddTeleportCost(ParseGil(tp.Groups["g"].Value));
            return;
        }

        // ---- 掉落内核 ----
        var loot = ItemLoot.Match(text);
        if (loot.Success)
        {
            var item = loot.Groups["item"].Value;
            if (_config.SiteSinglePlayerMode) _data.SiteItem(item);
            // 只统计：水晶晶簇 + 物品模块配置的特殊掉落物（其余忽略）
            if (item != "水晶晶簇" && !_config.ItemPrices.ContainsKey(item)) return;
            int count = 1;
            if (loot.Groups["count"].Success) int.TryParse(loot.Groups["count"].Value, out count);
            if (count < 1) count = 1;
            _data.AddItem(item, count, _data.CurrentTier);
            return;
        }

        // ---- 地图数 ----
        if (MapDone.IsMatch(text))
        {
            _data.AddMap(_config);
            return;
        }

        // ---- 启动 ----
        var ds = DutyStart.Match(text);
        if (ds.Success)
        {
            var name = ds.Groups["name"].Value;
            if (DungeonMap.TryGetValue(name, out var info))
            {
                var reg = TreasureData.MapRegistry(info.tier, info.temple);
                var reason = _data.SiteMapType == "G10" && reg?.mapId == "G10_DEEP" ? "deep_split" : "interrupted";
                var old = _data.SiteEnd(reason);
                if (old != null) SiteTaskCompleted?.Invoke(old);
                if (reg != null)
                {
                    _data.SiteStart(info.tier, reg.Value.mapId, reg.Value.zone, reg.Value.mode, reg.Value.doors);
                    SiteStarted?.Invoke();
                }
                _data.StartDuty(name, info.tier, info.temple, _config);
            }
            return;
        }

        // ---- 出洞计图 / 失败记录 ----
        var de = DutyEndRe.Match(text);
        if (de.Success)
        {
            var summary = _data.EndDuty(_config);
            var st = _data.SiteEnd("finish");
            if (st != null) SiteTaskCompleted?.Invoke(st);
            if (_config.DutyEndEcho) DutyEnd?.Invoke(summary);
            return;
        }

        // ---- 魔纹 ----
        if (Portal.IsMatch(text))
        {
            _data.AddPortal();
            return;
        }

        // ---- 最终区 + 选门结算 ----
        if (FinalUnlock.IsMatch(text))
        {
            _data.AddDoorPosition("X");
            _data.AddBottom();
            _data.FinalizeDoorPath();
            _data.SiteBottom();
            return;
        }

        // ---- 层数倒计时提示（任务情报/默语两种来源互相验证）----
        var lc = LayerCountdownRx.Match(text);
        if (lc.Success)
        {
            if (RecentDup(text)) return;
            if (int.TryParse(TreasureData.NormalizeRouteDigits(lc.Groups["ord"].Value), out var ord))
            {
                if (isEcho) _data.SiteLayerHint(ord, "echo");        // 默语频道来源
                else if (isHud) _data.SiteLayerHint(ord, "hud");     // 任务情报/系统提示来源
            }
            return;
        }

        // ---- 门图选门：系统消息「把手放到了门上！」（聊天/系统消息通道兜底；当帧记录选门方向）----
        if (HandOnDoorRx.IsMatch(text))
        {
            if (RecentDup(text)) return;
            var hIdx = text.IndexOf("把手放到了门上");
            var hActor = hIdx > 0 ? text.Substring(0, hIdx).Trim() : "";
            DoorHandActor?.Invoke(hActor);
            return;
        }

        // ---- 闸区封锁/解除提示 → 层号提示（自动校正用）----
        var al = AreaLockedRx.Match(text);
        if (al.Success)
        {
            if (RecentDup(text)) return;
            if (int.TryParse(TreasureData.NormalizeRouteDigits(al.Groups["ord"].Value), out var aord))
                _data.SiteLayerHint(aord, isEcho ? "echo" : "hud");
            return;
        }
        var au = AreaUnlockedRx.Match(text);
        if (au.Success)
        {
            if (RecentDup(text)) return;
            if (int.TryParse(TreasureData.NormalizeRouteDigits(au.Groups["ord"].Value), out var uord))
                _data.SiteLayerHint(uord, isEcho ? "echo" : "hud");
            return;
        }

        // ---- 选门位置记录（层号由任务流状态机驱动）----
        var dp = DoorPos.Match(text);
        if (dp.Success)
        {
            if (RecentDup(text)) return;
            var pos = dp.Groups["pos"].Value;
            _data.AddDoorPosition(pos);
            // 打开了通往第X区：X是下一层目标层号，不作为当前层号提示；只触发开门事件
            if (text.StartsWith("打开了通往"))
            {
                if (int.TryParse(TreasureData.NormalizeRouteDigits(pos), out var ord)) _data.SiteNextLayerHint(ord);
                DoorOpened?.Invoke();
            }
            return;
        }

        // ---- 神殿任务情报层数："第 N/5 召唤" 括号数字（hud 层数信号）----
        var pn = PlateSummonNumRx.Match(text);
        if (pn.Success)
        {
            if (int.TryParse(TreasureData.NormalizeRouteDigits(pn.Groups[1].Value), out var ord))
                _data.SiteLayerHint(ord, "hud");
            return;
        }

        // ---- 全神殿计算 ----
        var fr = FloorRitual.Match(text);
        if (fr.Success)
        {
            var yishi = fr.Groups["yishi"].Value;
            if (yishi == "召唤式变动") _data.SiteTransform();
            _data.SiteSetSummon(yishi); // 记录召唤类型，不换层（换层由"启动了召唤魔法阵"驱动）
            if (FloorMap.TryGetValue(yishi, out var cat))
            {
                _data.AddFloor(cat);
                _data.CurrentPortalFloors.Add(yishi);
            }
            return;
        }

        // ---- 各层下底boss ----
        var bd = BossDown.Match(text);
        if (bd.Success)
        {
            var boss = bd.Groups["boss"].Value;
            if (BossMap.TryGetValue(boss, out var bi))
                _data.BossDefeated(bi.tier, bi.zp, bi.elephant);
            return;
        }

        // ---- 招募进组重置 ----
        var jr = JoinRecruit.Match(text);
        if (jr.Success)
        {
            var leader = jr.Groups["leader"].Value;
            if (_config.AutoResetOnParty && leader != _data.LastLeader)
            {
                _data.Reset();
                ResetDone?.Invoke();
            }
            _data.RecruitmentText = jr.Groups["text"].Value;
            _data.RecruitmentLeader = leader;
            _data.LastLeader = leader;
            return;
        }

        // ---- 自开招募重置 ----
        if (SelfRecruit.IsMatch(text))
        {
            if (_config.AutoResetOnParty)
            {
                _data.Reset();
                ResetDone?.Invoke();
            }
            return;
        }

        // ---- 加入小队重置 ----
        var jp = JoinParty.Match(text);
        if (jp.Success)
        {
            var leader = jp.Groups["leader"].Value;
            if (_config.AutoResetOnParty && leader != _data.LastLeader)
            {
                _data.Reset();
                ResetDone?.Invoke();
            }
            _data.LastLeader = leader;
            return;
        }

        // ---- roll提醒 ----
        if (RollHint.IsMatch(text))
        {
            if (_config.RollReminder && (DateTime.Now - _lastRollRemind).TotalSeconds > 5)
            {
                _lastRollRemind = DateTime.Now;
                RollReminder?.Invoke();
            }
            return;
        }

        // ---- 门发光 ----
        var dg = DoorGlowRe.Match(text);
        if (dg.Success)
        {
            var gm = SiteGlowRx.Match(text);
            if (gm.Success)
                _data.SiteGlow(gm.Groups[1].Value == "左侧" ? "左" : gm.Groups[1].Value == "右侧" ? "右" : "中");
            if (_config.DoorGlowNotice) DoorGlow?.Invoke(dg.Groups["door"].Value);
            return;
        }

        // ---- 观测站：钥匙/战利品 ----
        if (SiteKeyRx.IsMatch(text))
        {
            if (RecentDup(text)) return;
            _data.SiteKey();
            return;
        }
        if (PlateMagicRx.IsMatch(text))
        {
            if (RecentDup(text)) return;
            _data.SitePlateMagicArray();  // 聊天关键词 fallback（LogMessage 3768 为主信号）
            _data.SitePlateMagic();       // 递增 echo 层数提示（HUD 校验辅助）
            return;
        }
        if (GreedRx.IsMatch(text))
        {
            _data.SiteGreedTrigger();
            return;
        }
        if (GreedBoomRx.IsMatch(text))
        {
            _data.SiteGreedResult(false);
            return;
        }
        if (TrapForceRx.IsMatch(text))
        {
            _data.SiteTrapForced();
            return;
        }
        if (CofferRx.IsMatch(text))
        {
            CofferOpened?.Invoke();
            return;
        }
        // ---- 观测站战利品：0039 队伍ROLL / 083E 个人(单人模式) ----
        var si = SiteItemRx.Match(text);
        if (si.Success)
        {
            if (RecentDup(text)) return;
            _data.SiteItem(si.Groups[1].Value.Trim());
            return;
        }
    }

    private string? _lastSiteText;
    private DateTime _lastSiteTime;

    /// <summary>ACT 2秒重复日志去重（规范§1）</summary>
    private bool RecentDup(string t)
    {
        if (t == _lastSiteText && (DateTime.Now - _lastSiteTime).TotalSeconds < 2) return true;
        _lastSiteText = t; _lastSiteTime = DateTime.Now;
        return false;
    }

    private static double ParseGil(string s)
    {
        double.TryParse(s.Replace(",", ""), out var v);
        return v;
    }

    public void Dispose()
    {
        _chatGui.ChatMessage -= OnChatMessage;
        _chatGui.LogMessage -= OnLogMessage;
    }
}
