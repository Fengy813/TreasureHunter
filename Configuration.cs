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

    #region 界面选项
    /// <summary>掉落页只显示特殊掉落物（物品模块配置的）</summary>
    public bool LootOnlySpecial { get; set; } = false;

    /// <summary>主题：固定 FF14 原生（保留字段兼容旧配置）</summary>
    public int Theme { get; set; } = 1;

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

    /// <summary>运行时市价缓存（万G），不持久化</summary>
    [JsonIgnore]
    public Dictionary<string, double> LivePrices { get; set; } = new();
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
    #endregion

    #region 报表包含项（统计类 6.5-6.8）
    public bool ReportIncludeTemple { get; set; } = true;
    public bool ReportIncludeCanal { get; set; } = true;
    public bool ReportIncludeExtra { get; set; } = true;
    public bool ReportIncludeRecruitment { get; set; } = true;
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

    #region 物品价格表
    /// <summary>物品名称 -> 单价（万G）</summary>
    public Dictionary<string, double> ItemPrices { get; set; } = new()
    {
        { "半角菌", 3300 },
        { "小小羊", 550 },
        { "幻梦武器箱", 600 },
        { "索取小猫", 180 },
        { "神话传令官布料", 50 },
        { "能量饮料GG", 100 },
        { "羊角笛", 80 },
        { "健身地垫", 60 },
        { "永护塔路灯", 40 },
        { "火炬", 30 },
        { "运动布", 20 },
        { "靛蓝斜纹布", 15 },
    };

    /// <summary>物品出货后额外加工资（万G/次）</summary>
    public Dictionary<string, double> ItemBonusWage { get; set; } = new()
    {
        { "半角菌", 100 },
        { "小小羊", 10 },
    };
    #endregion

    /// <summary>历史分段记录（最多保留50条）</summary>
    public List<SessionSnapshot> SavedSnapshots { get; set; } = new();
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
