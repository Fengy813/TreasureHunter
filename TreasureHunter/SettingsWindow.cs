using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;

namespace TreasureHunter;

/// <summary>
/// 设置窗口 - 粉彩风格；模块开关对齐XML文件夹勾选
/// </summary>
public class SettingsWindow : Window, IDisposable
{
    private readonly Configuration _config;
    private readonly Plugin _plugin;

    private int _tempWorkerCount;
    private double _tempWagePerMap;
    private double _tempMapCost;
    private double _tempAdditionalCost;
    private string _newItemName = "";
    private double _newItemPrice;
    private double _newItemBonus;

    private static readonly Vector4 BgColor = new(0.16f, 0.13f, 0.22f, 0.97f);
    private static readonly Vector4 Sakura = new(1f, 0.72f, 0.80f, 1f);
    private static readonly Vector4 Lavender = new(0.76f, 0.69f, 0.88f, 1f);
    private static readonly Vector4 Mint = new(0.71f, 0.92f, 0.84f, 1f);
    private static readonly Vector4 Sky = new(0.63f, 0.91f, 0.90f, 1f);
    private static readonly Vector4 TextColor = new(1f, 0.96f, 0.97f, 1f);
    private static readonly Vector4 SubText = new(0.72f, 0.68f, 0.80f, 1f);

    public SettingsWindow(Plugin plugin, Configuration config)
        : base("挖宝会计 - 设置 ##TreasureHunterSettings",
               ImGuiWindowFlags.NoScrollbar |
               ImGuiWindowFlags.AlwaysAutoResize)
    {
        _plugin = plugin;
        _config = config;

        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(440, 400),
            MaximumSize = new Vector2(640, 950)
        };

        LoadTempValues();
    }

    private void LoadTempValues()
    {
        _tempWorkerCount = _config.WorkerCount;
        _tempWagePerMap = _config.WagePerMapPerPerson;
        _tempMapCost = _config.MapCostPerMap;
        _tempAdditionalCost = _config.AdditionalCost;
    }

    public override void Draw()
    {
        PushStyle();

        ImGui.TextColored(Sakura, "挖宝会计 · 设置");
        ImGui.Spacing();

        if (ImGui.BeginTabBar("SettingsTabs"))
        {
            if (ImGui.BeginTabItem("工资"))
            {
                ImGui.Spacing();
                DrawWageSettings();
                ImGui.EndTabItem();
            }
            if (ImGui.BeginTabItem("物品"))
            {
                ImGui.Spacing();
                DrawItemPriceSettings();
                ImGui.EndTabItem();
            }
            if (ImGui.BeginTabItem("模块"))
            {
                ImGui.Spacing();
                DrawModuleToggles();
                ImGui.EndTabItem();
            }
            if (ImGui.BeginTabItem("发送"))
            {
                ImGui.Spacing();
                DrawSendSettings();
                ImGui.EndTabItem();
            }
            ImGui.EndTabBar();
        }

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Spacing();

        if (ImGui.Button("保存设置", new Vector2(110, 28)))
            _plugin.SaveConfig();

        ImGui.SameLine();
        ImGui.TextColored(SubText, "修改即时生效，保存后下次启动仍保留");

        PopStyle();
    }

    #region 样式
    private void PushStyle()
    {
        ImGui.PushStyleColor(ImGuiCol.WindowBg, BgColor);
        ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(0.35f, 0.28f, 0.45f, 1f));
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, new Vector4(0.45f, 0.36f, 0.56f, 1f));
        ImGui.PushStyleColor(ImGuiCol.ButtonActive, new Vector4(0.30f, 0.24f, 0.40f, 1f));
        ImGui.PushStyleColor(ImGuiCol.FrameBg, new Vector4(0.30f, 0.25f, 0.40f, 1f));
        ImGui.PushStyleColor(ImGuiCol.FrameBgHovered, new Vector4(0.36f, 0.30f, 0.47f, 1f));
        ImGui.PushStyleColor(ImGuiCol.Tab, new Vector4(0.28f, 0.23f, 0.38f, 1f));
        ImGui.PushStyleColor(ImGuiCol.TabHovered, new Vector4(0.55f, 0.42f, 0.62f, 1f));
        ImGui.PushStyleColor(ImGuiCol.TabActive, new Vector4(0.62f, 0.45f, 0.66f, 1f));
        ImGui.PushStyleColor(ImGuiCol.CheckMark, Sakura);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowRounding, 12f);
        ImGui.PushStyleVar(ImGuiStyleVar.FrameRounding, 8f);
        ImGui.PushStyleVar(ImGuiStyleVar.ChildRounding, 10f);
        ImGui.PushStyleVar(ImGuiStyleVar.TabRounding, 8f);
    }

    private void PopStyle()
    {
        ImGui.PopStyleVar(4);
        ImGui.PopStyleColor(10);
    }
    #endregion

    private void DrawWageSettings()
    {
        ImGui.TextColored(Sakura, "工资配置");
        ImGui.Spacing();

        ImGui.TextColored(TextColor, "打工仔人数（不含老板）:");
        ImGui.SameLine();
        ImGui.PushItemWidth(90);
        if (ImGui.InputInt("##WorkerCount", ref _tempWorkerCount, 1, 1))
        {
            _tempWorkerCount = Math.Clamp(_tempWorkerCount, 1, 63);
            _config.WorkerCount = _tempWorkerCount;
        }
        ImGui.PopItemWidth();

        ImGui.TextColored(TextColor, "每人每图工资（万G）:");
        ImGui.SameLine();
        ImGui.PushItemWidth(110);
        if (ImGui.InputDouble("##WagePerMap", ref _tempWagePerMap, 0.5, 1, "%.2f"))
        {
            _tempWagePerMap = Math.Max(0, _tempWagePerMap);
            _config.WagePerMapPerPerson = _tempWagePerMap;
        }
        ImGui.PopItemWidth();

        ImGui.TextColored(TextColor, "每图图钱（万G）:");
        ImGui.SameLine();
        ImGui.PushItemWidth(110);
        if (ImGui.InputDouble("##MapCost", ref _tempMapCost, 0.5, 1, "%.2f"))
        {
            _tempMapCost = Math.Max(0, _tempMapCost);
            _config.MapCostPerMap = _tempMapCost;
        }
        ImGui.PopItemWidth();

        ImGui.TextColored(TextColor, "附加成本（万G）:");
        ImGui.SameLine();
        ImGui.PushItemWidth(110);
        if (ImGui.InputDouble("##AdditionalCost", ref _tempAdditionalCost, 1, 10, "%.1f"))
        {
            _tempAdditionalCost = Math.Max(0, _tempAdditionalCost);
            _config.AdditionalCost = _tempAdditionalCost;
        }
        ImGui.PopItemWidth();

        bool useRecorded = _config.UseRecordedWage;
        if (ImGui.Checkbox("成本用交易记录工资（代替按人数推算）", ref useRecorded))
            _config.UseRecordedWage = useRecorded;

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Spacing();

        ImGui.TextColored(Sky, "工资计算器");
        ImGui.TextColored(SubText, "由「一车总图 + 每人总工资」反推每人每图工资:");

        int tempTotalMaps = 50;
        double tempTotalWagePerPerson = 200;

        ImGui.TextColored(TextColor, "一车总图:");
        ImGui.SameLine();
        ImGui.PushItemWidth(90);
        ImGui.InputInt("##CalcTotalMaps", ref tempTotalMaps);
        ImGui.PopItemWidth();

        ImGui.TextColored(TextColor, "每人总工资（万G）:");
        ImGui.SameLine();
        ImGui.PushItemWidth(110);
        ImGui.InputDouble("##CalcTotalWage", ref tempTotalWagePerPerson, 10, 50, "%.0f");
        ImGui.PopItemWidth();

        if (tempTotalMaps > 0)
        {
            double perMap = tempTotalWagePerPerson / tempTotalMaps;
            ImGui.TextColored(Mint, $"→ 每人每图: {perMap:F1} 万G");
            ImGui.SameLine();
            if (ImGui.SmallButton("应用"))
            {
                _tempWagePerMap = perMap;
                _config.WagePerMapPerPerson = _tempWagePerMap;
            }
        }
    }

    private void DrawItemPriceSettings()
    {
        ImGui.TextColored(Sakura, "物品价格管理");
        ImGui.Spacing();

        ImGui.BeginChild("ItemList", new Vector2(0, 220), true);

        if (_config.ItemPrices.Count == 0)
            ImGui.TextColored(SubText, "还没有配置物品，在下方添加吧~");

        var itemsToRemove = new List<string>();
        foreach (var kv in _config.ItemPrices)
        {
            string name = kv.Key;
            double price = kv.Value;
            double bonus = 0;
            _config.ItemBonusWage.TryGetValue(name, out bonus);

            ImGui.Bullet();
            ImGui.TextColored(TextColor, name);
            ImGui.SameLine(150);
            ImGui.TextColored(Sky, $"单价: {price:N0}万");
            ImGui.SameLine(280);
            ImGui.TextColored(Mint, $"加工资: {bonus:N0}万");
            ImGui.SameLine(410);
            if (ImGui.SmallButton($"删除##{name}"))
                itemsToRemove.Add(name);
        }

        foreach (var name in itemsToRemove)
        {
            _config.ItemPrices.Remove(name);
            _config.ItemBonusWage.Remove(name);
        }

        ImGui.EndChild();

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Spacing();

        ImGui.TextColored(Sky, "添加新物品");
        ImGui.Spacing();

        ImGui.TextColored(TextColor, "物品名称:");
        ImGui.SameLine();
        ImGui.PushItemWidth(160);
        ImGui.InputText("##NewItemName", ref _newItemName, 30);
        ImGui.PopItemWidth();

        ImGui.TextColored(TextColor, "单价（万G）:");
        ImGui.SameLine();
        ImGui.PushItemWidth(100);
        ImGui.InputDouble("##NewItemPrice", ref _newItemPrice, 10, 100, "%.0f");
        ImGui.PopItemWidth();

        ImGui.TextColored(TextColor, "加工资（万G/人）:");
        ImGui.SameLine();
        ImGui.PushItemWidth(100);
        ImGui.InputDouble("##NewItemBonus", ref _newItemBonus, 1, 10, "%.0f");
        ImGui.PopItemWidth();

        ImGui.Spacing();
        if (ImGui.Button("添加物品", new Vector2(110, 26)))
        {
            if (!string.IsNullOrWhiteSpace(_newItemName))
            {
                _config.ItemPrices[_newItemName.Trim()] = _newItemPrice;
                _config.ItemBonusWage[_newItemName.Trim()] = _newItemBonus;
                _newItemName = "";
                _newItemPrice = 0;
                _newItemBonus = 0;
            }
        }
    }

    private void DrawModuleToggles()
    {
        ImGui.TextColored(Sakura, "功能模块（对齐ACT版勾选）");
        ImGui.Spacing();

        bool v;

        v = _config.EnableAutoDetect;
        if (ImGui.Checkbox("基础功能：自动检测日志", ref v)) _config.EnableAutoDetect = v;

        v = _config.AutoResetOnParty;
        if (ImGui.Checkbox("重置类：进招募/自开招募/加小队自动重置", ref v)) _config.AutoResetOnParty = v;
        ImGui.TextColored(SubText, "　　同一队长不重复重置");

        v = _config.RollReminder;
        if (ImGui.Checkbox("小队类：roll点提醒", ref v)) _config.RollReminder = v;

        v = _config.DoorGlowNotice;
        if (ImGui.Checkbox("门发光提醒", ref v)) _config.DoorGlowNotice = v;

        v = _config.DutyEndEcho;
        if (ImGui.Checkbox("出洞计图默语显示", ref v)) _config.DutyEndEcho = v;

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Spacing();
        ImGui.TextColored(Lavender, "报表包含项（统计类）");

        v = _config.ReportIncludeTemple;
        if (ImGui.Checkbox("包含神殿层数", ref v)) _config.ReportIncludeTemple = v;

        v = _config.ReportIncludeCanal;
        if (ImGui.Checkbox("包含运河/选门路线", ref v)) _config.ReportIncludeCanal = v;

        v = _config.ReportIncludeExtra;
        if (ImGui.Checkbox("包含额外怪(洋葱/宝团/大象)", ref v)) _config.ReportIncludeExtra = v;

        v = _config.ReportIncludeRecruitment;
        if (ImGui.Checkbox("包含招募信息", ref v)) _config.ReportIncludeRecruitment = v;

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Spacing();
        ImGui.TextColored(SubText, "提示：修改立即生效，但需点击「保存设置」才会持久化。");
        ImGui.TextColored(SubText, "标记类/青魔挂件/CSV表格依赖外部插件，未移植。");

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Spacing();
        ImGui.TextColored(Lavender, "悬浮球大小");
        int ballSize = _config.FloatBallSize;
        ImGui.PushItemWidth(200);
        if (ImGui.SliderInt("##BallSize", ref ballSize, 48, 160, "%d px"))
            _config.FloatBallSize = ballSize;
        ImGui.PopItemWidth();
        ImGui.TextColored(SubText, "也可以悬停悬浮球滚轮调整");
    }

    private void DrawSendSettings()
    {
        ImGui.TextColored(Sakura, "发送方式（鲶鱼精邮差）");
        ImGui.Spacing();

        string[] modes = { "自动（IPC优先→HTTP→剪贴板）", "仅 IPC", "仅 HTTP", "仅剪贴板" };
        int mode = Math.Clamp(_config.SendMode, 0, 3);
        ImGui.PushItemWidth(260);
        if (ImGui.Combo("##SendMode", ref mode, modes, modes.Length))
            _config.SendMode = mode;
        ImGui.PopItemWidth();

        ImGui.TextColored(TextColor, "邮差 HTTP 端口:");
        ImGui.SameLine();
        int port = _config.PostNamazuPort;
        ImGui.PushItemWidth(90);
        if (ImGui.InputInt("##Port", ref port))
            _config.PostNamazuPort = Math.Clamp(port, 1, 65535);
        ImGui.PopItemWidth();

        ImGui.Spacing();
        if (ImGui.Button("测试连接", new Vector2(100, 26)))
            _plugin.TestPostNamazu();
        ImGui.SameLine();
        if (ImGui.Button("重新探测IPC", new Vector2(110, 26)))
            _plugin.RefreshBridge();

        ImGui.Spacing();
        ImGui.TextColored(Sky, $"状态: {_plugin.BridgeStatus}");
        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Spacing();
        ImGui.TextColored(SubText, "小队查询/汇报时优先经邮差代发 /p；");
        ImGui.TextColored(SubText, "邮差不可用自动回退默语+剪贴板。");
        ImGui.TextColored(SubText, "HTTP 接口: POST http://127.0.0.1:端口/command");
    }

    public void Dispose() { }
}
