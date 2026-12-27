using System;
using System.Collections.Generic;
using Newtonsoft.Json;

namespace TreasureHunter;

/// <summary>
/// 插件配置 - 模块开关与报表选项
/// </summary>
[Serializable]
public class Configuration
{
    public int Version { get; set; } = 2;

    #region 工资设置
    /// <summary>工资计算模块总开关（关闭时成本=交易记录工资+物品加工资）</summary>
    public bool WageModuleEnabled { get; set; } = false;

    /// <summary>打工仔人数（不含老板）</summary>
    public int WorkerCount { get; set; } = 7;

    /// <summary>每人每图工资（万G）</summary>
    public double WagePerMapPerPerson { get; set; } = 5.0;

    /// <summary>附加成本（万G）</summary>
    public double AdditionalCost { get; set; } = 0.0;
    #endregion

    #region 模块开关
    /// <summary>基础功能：自动检测</summary>
    public bool EnableAutoDetect { get; set; } = true;

    /// <summary>重置类：进招募/自开招募/加小队时自动重置（同队长不重置）</summary>
    public bool AutoResetOnParty { get; set; } = true;

    /// <summary>小队类：roll点提醒</summary>
    public bool RollReminder { get; set; } = true;

    /// <summary>门发光提醒</summary>
    public bool DoorGlowNotice { get; set; } = true;

    /// <summary>出洞计图默语显示</summary>
    public bool DutyEndEcho { get; set; } = true;

    /// <summary>购买地图自动记录（仅wiki白名单地图，金额取市价或手动 map 单价）</summary>
    public bool MapAutoRecord { get; set; } = false;

    /// <summary>掉线保护：本地会话存档</summary>
    public bool PersistSession { get; set; } = true;

    /// <summary>选门骰子结果是否发送至小队</summary>
    public bool DiceSendParty { get; set; } = true;

    /// <summary>骰子小队语句模板（{choices}=选项数 {result}=结果）</summary>
    public string DicePartyText { get; set; } = "选门骰子({choices}选1): {result}<1><2><3>";

    /// <summary>内置副本记录收集（对象表+聊天，脱离ACT）</summary>
    public bool SiteAutoRecord { get; set; } = true;

    /// <summary>选门自动判定（关闭则仅手动点选计入待传）</summary>
    public bool SiteAutoDoor { get; set; } = true;

    /// <summary>贡献者昵称（随任务上报，便于站点隔离溯源）</summary>
    public string SiteContributor { get; set; } = "";

    /// <summary>发送后端：0鲶鱼精邮差 1内置原生(默认) 2仅剪贴板</summary>
    public int SendBackend { get; set; } = 1;

    /// <summary>观测站自动上传（关闭=手动模式：仅暂存，点手动上传才传）</summary>
    public bool SiteUploadEnabled { get; set; } = false;

    /// <summary>包级只读观察开关（默认关）</summary>
    public bool PacketObserveEnabled { get; set; } = false;

    /// <summary>包级观察知情同意（第三方工具风险自负）</summary>
    public bool PacketObserveConsent { get; set; } = false;

    /// <summary>原始包落盘校准（仅调试）</summary>
    public bool PacketRawCapture { get; set; } = false;

    /// <summary>同意时的游戏版本闸门</summary>
    public string PacketGateVersion { get; set; } = "";

    /// <summary>贡献数据知情同意（上传前置，规范§5.5）</summary>
    public bool SiteConsentGiven { get; set; } = false;

    /// <summary>单人模式：同时收个人战利品(083E)</summary>
    public bool SiteSinglePlayerMode { get; set; } = false;

    /// <summary>开启宝箱后自动发送小队</summary>
    public bool CofferAutoParty { get; set; } = false;

    /// <summary>宝箱小队语句模板（{advice}=本站选门建议 {items}=本层战利品）</summary>
    public string CofferPartyText { get; set; } = "{advice}<1><2><3>";

    /// <summary>全面交叉验证（上传开关前置条件）</summary>
    public bool CrossValidateFull { get; set; } = false;

    /// <summary>标定快照：物体差分落盘 object_capture.jsonl</summary>
    public bool CalibCapture { get; set; } = false;
    #endregion

    #region 提醒自定义（语句+频道：0默语 1小队）
    public int RollChannel { get; set; } = 0;
    public string RollText { get; set; } = "roll一下点/捡皮袋/宝箱!<1><2><3>";

    public int DoorGlowChannel { get; set; } = 0;
    public string DoorGlowText { get; set; } = "{door}{door}{door}！！<1><2><3>";

    public int DutyEndChannel { get; set; } = 0;
    public string DutyEndText { get; set; } = "完成地图数: {maps}　绿图: {green}　洞: {portals}　底: {bottoms}<1><2><3>";
    #endregion

    #region 报表包含项（统计类）
    public bool ReportIncludeTemple { get; set; } = true;
    public bool ReportIncludeCanal { get; set; } = true;
    public bool ReportIncludeExtra { get; set; } = true;
    public bool ReportIncludeRecruitment { get; set; } = true;

    /// <summary>报表只输出特殊掉落物（物品模块配置的）</summary>
    public bool ReportOnlySpecial { get; set; } = false;
    #endregion

    #region 窗口状态
    public bool MainWindowVisible { get; set; } = true;
    public bool SettingsWindowVisible { get; set; } = false;

    /// <summary>悬浮球直径（像素）</summary>
    public int FloatBallSize { get; set; } = 84;
    #endregion

    #region 发送方式（鲶鱼精邮差）
    /// <summary>0=自动(IPC优先,HTTP次之) 1=仅IPC 2=仅HTTP 3=仅剪贴板</summary>
    public int SendMode { get; set; } = 0;

    /// <summary>鲶鱼精邮差 HTTP 端口</summary>
    public int PostNamazuPort { get; set; } = 2019;
    #endregion

    #region 界面选项
    /// <summary>掉落页只显示特殊掉落物（物品模块配置的）</summary>
    public bool LootOnlySpecial { get; set; } = false;

    /// <summary>主题：0原生 1工业风 2像素风 3简约风（仅配色）</summary>
    public int Theme { get; set; } = 0;

    /// <summary>字号缩放（0.8–1.6）</summary>
    public float FontScale { get; set; } = 1.0f;

    /// <summary>自定义头像路径（空=内置贴图）</summary>
    public string AvatarPath { get; set; } = "";

    /// <summary>分辨率自动适配总开关</summary>
    public bool AutoUiScale { get; set; } = true;

    /// <summary>手动整体缩放（0.75–2.0，自动关闭时生效）</summary>
    public float UiScale { get; set; } = 1.0f;

    /// <summary>字体随分辨率自动调整</summary>
    public bool AutoFontScale { get; set; } = true;

    /// <summary>掉落估值自动化（Universalis 市价）总开关</summary>
    public bool AutoPriceEnabled { get; set; } = false;

    /// <summary>Universalis 服务器名（空=取当前角色所在服）</summary>
    public string UniversalisWorld { get; set; } = "";

    /// <summary>新手引导已完成</summary>
    public bool GuideDone { get; set; } = false;

    /// <summary>支出输入记忆：上次传送费</summary>
    public double LastTeleportInput { get; set; } = 0;

    /// <summary>支出输入记忆：上次买图金额</summary>
    public double LastMapInput { get; set; } = 0;

    /// <summary>运行时市价缓存（万G），不持久化</summary>
    [JsonIgnore]
    public Dictionary<string, double> LivePrices { get; set; } = new();

    /// <summary>文字颜色分级自定义（key: accent/text/sub/good/bad/info/warn/banner；RGBA 0-1；缺省=主题色）</summary>
    public Dictionary<string, float[]> TextColors { get; set; } = new();
    #endregion

    #region 物品表（按地图版本分组）
    /// <summary>物品名称 -> 手动单价/锁定估价（万G）</summary>
    public Dictionary<string, double> ItemPrices { get; set; } = new()
    {
        { "羊角笛", 1100 },
        { "小小羊", 160 },
        { "索取小猫", 50 },
        { "幻梦武器箱", 300 },
        { "深层传送魔纹的地图", 15 },
    };

    /// <summary>物品出货后额外加工资（万G/次）</summary>
    public Dictionary<string, double> ItemBonusWage { get; set; } = new()
    {
        { "羊角笛", 50 },
        { "小小羊", 10 },
        { "幻梦武器箱", 20 },
    };

    /// <summary>物品所属地图版本（G8/G10/G12/G14/G15/G17/G18/绿图）</summary>
    public Dictionary<string, string> ItemTiers { get; set; } = new()
    {
        { "羊角笛", "G18" },
        { "小小羊", "G18" },
        { "索取小猫", "G18" },
        { "幻梦武器箱", "G18" },
        { "深层传送魔纹的地图", "G10" },
    };

    /// <summary>锁定手动价（true=忽略自动估价）</summary>
    public Dictionary<string, bool> PriceLocked { get; set; } = new();

    /// <summary>特殊掉落物勾选（缺省视为已勾选）</summary>
    public Dictionary<string, bool> ItemSpecial { get; set; } = new();
    #endregion

    #region 地图购买白名单（wiki 名称）与手动单价（G）
    /// <summary>地图名称 -> 手动单价（G），键集合即自动记录白名单</summary>
    public Dictionary<string, double> MapPrices { get; set; } = new()
    {
        { "陈旧的巨龙革地图", 5000 },        // G8
        { "陈旧的瞪羚革地图", 8000 },        // G10
        { "陈旧的缠尾蛟革地图", 10000 },     // G12
        { "陈旧的金毗罗鳄革地图", 12000 },   // G14
        { "陈旧的蛇牛革地图", 12000 },       // G15
        { "陈旧的狞豹革地图", 15000 },       // G17
        { "陈旧的卡冈图亚革地图", 24000 },   // G18
    };
    #endregion

    /// <summary>历史分段记录（最多保留50条）</summary>
    public List<SessionSnapshot> SavedSnapshots { get; set; } = new();

    /// <summary>是否特殊掉落物（未显式取消勾选默认视为是）</summary>
    public bool IsSpecial(string name) =>
        !ItemSpecial.TryGetValue(name, out var v) || v;
}

/// <summary>
/// 一段挖宝的结算快照
/// </summary>
[Serializable]
public class SessionSnapshot
{
    public DateTime Time { get; set; } = DateTime.Now;

    public int MapNum { get; set; }
    public int GreenMapNum { get; set; }
    public int PortalNum { get; set; }
    public int BottomNum { get; set; }
    public int TempleNum { get; set; }

    public int OnionSuccess { get; set; }
    public int OnionFail { get; set; }
    public int TuanSuccess { get; set; }
    public int TuanFail { get; set; }
    public int ElephantSuccess { get; set; }
    public int ElephantFail { get; set; }

    public double Gil { get; set; }
    public double WorkMoney { get; set; }

    public double WageCost { get; set; }
    public double TeleportCost { get; set; }
    public double MapPurchaseCost { get; set; }

    public double Revenue { get; set; }
    public double Cost { get; set; }
    public double Profit { get; set; }

    /// <summary>物品摘要（名称 xN）</summary>
    public List<string> Items { get; set; } = new();

    /// <summary>选门/层数摘要</summary>
    public string RouteSummary { get; set; } = "";
}
