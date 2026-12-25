using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Windowing;

namespace TreasureHunter;

/// <summary>
/// 主窗口 - 二次元粉彩风格（樱花粉×薰衣草紫×奶油色）
/// 分页：总览 / 掉落 / 路线 / 历史
/// </summary>
public class MainWindow : Window, IDisposable
{
    private readonly Configuration _config;
    private readonly TreasureData _data;
    private readonly Plugin _plugin;
    private readonly ISharedImmediateTexture _iconTexture;

    // 支出录入临时输入
    private double _inputTeleport;
    private double _inputMapBuy;

    // 粉彩主题
    private static readonly Vector4 BgColor = new(0.16f, 0.13f, 0.22f, 0.97f);
    private static readonly Vector4 CardBg = new(0.24f, 0.20f, 0.33f, 0.92f);
    private static readonly Vector4 CardBorder = new(0.76f, 0.69f, 0.88f, 0.35f);
    private static readonly Vector4 Sakura = new(1f, 0.72f, 0.80f, 1f);
    private static readonly Vector4 Lavender = new(0.76f, 0.69f, 0.88f, 1f);
    private static readonly Vector4 Mint = new(0.71f, 0.92f, 0.84f, 1f);
    private static readonly Vector4 Butter = new(1f, 0.85f, 0.76f, 1f);
    private static readonly Vector4 Sky = new(0.63f, 0.91f, 0.90f, 1f);
    private static readonly Vector4 Plum = new(0.25f, 0.15f, 0.30f, 1f);
    private static readonly Vector4 TextColor = new(1f, 0.96f, 0.97f, 1f);
    private static readonly Vector4 SubText = new(0.72f, 0.68f, 0.80f, 1f);
    private static readonly Vector4 GoodGreen = new(0.55f, 0.93f, 0.65f, 1f);
    private static readonly Vector4 BadRed = new(1f, 0.55f, 0.60f, 1f);

    public MainWindow(Plugin plugin, Configuration config, TreasureData data, ISharedImmediateTexture iconTexture)
        : base("挖宝会计 ##TreasureHunter",
               ImGuiWindowFlags.NoCollapse)
    {
        _plugin = plugin;
        _config = config;
        _data = data;
        _iconTexture = iconTexture;

        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(360, 320),
            MaximumSize = new Vector2(1200, 1600)
        };

        IsOpen = config.MainWindowVisible;
        ShowCloseButton = true;
    }

    /// <summary>标题栏叉掉 → 恢复悬浮球</summary>
    public override void OnClose()
    {
        _plugin.CollapseToBall();
    }

    public override void Draw()
    {
        PushStyle();

        DrawBanner();
        ImGui.Spacing();

        if (ImGui.BeginTabBar("MainTabs"))
        {
            if (ImGui.BeginTabItem("总览"))
            {
                ImGui.Spacing();
                DrawOverview();
                ImGui.EndTabItem();
            }
            if (ImGui.BeginTabItem("掉落"))
            {
                ImGui.Spacing();
                DrawLoot();
                ImGui.EndTabItem();
            }
            if (ImGui.BeginTabItem("路线"))
            {
                ImGui.Spacing();
                DrawRoutes();
                ImGui.EndTabItem();
            }
            if (ImGui.BeginTabItem("历史"))
            {
                ImGui.Spacing();
                DrawHistory();
                ImGui.EndTabItem();
            }
            ImGui.EndTabBar();
        }

        ImGui.Spacing();
        DrawActionRow();

        PopStyle();
    }

    #region 样式
    private void PushStyle()
    {
        ImGui.PushStyleColor(ImGuiCol.WindowBg, BgColor);
        ImGui.PushStyleColor(ImGuiCol.Border, CardBorder);
        ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(0.35f, 0.28f, 0.45f, 1f));
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, new Vector4(0.45f, 0.36f, 0.56f, 1f));
        ImGui.PushStyleColor(ImGuiCol.ButtonActive, new Vector4(0.30f, 0.24f, 0.40f, 1f));
        ImGui.PushStyleColor(ImGuiCol.FrameBg, new Vector4(0.30f, 0.25f, 0.40f, 1f));
        ImGui.PushStyleColor(ImGuiCol.FrameBgHovered, new Vector4(0.36f, 0.30f, 0.47f, 1f));
        ImGui.PushStyleColor(ImGuiCol.TitleBgActive, new Vector4(0.30f, 0.22f, 0.40f, 1f));
        ImGui.PushStyleColor(ImGuiCol.Tab, new Vector4(0.28f, 0.23f, 0.38f, 1f));
        ImGui.PushStyleColor(ImGuiCol.TabHovered, new Vector4(0.55f, 0.42f, 0.62f, 1f));
        ImGui.PushStyleColor(ImGuiCol.TabActive, new Vector4(0.62f, 0.45f, 0.66f, 1f));
        ImGui.PushStyleColor(ImGuiCol.Header, new Vector4(0.35f, 0.28f, 0.45f, 1f));
        ImGui.PushStyleColor(ImGuiCol.HeaderHovered, new Vector4(0.45f, 0.36f, 0.56f, 1f));
        ImGui.PushStyleColor(ImGuiCol.HeaderActive, new Vector4(0.55f, 0.42f, 0.62f, 1f));
        ImGui.PushStyleColor(ImGuiCol.PlotHistogram, Sakura);
        ImGui.PushStyleColor(ImGuiCol.CheckMark, Sakura);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowRounding, 12f);
        ImGui.PushStyleVar(ImGuiStyleVar.FrameRounding, 8f);
        ImGui.PushStyleVar(ImGuiStyleVar.ChildRounding, 10f);
        ImGui.PushStyleVar(ImGuiStyleVar.TabRounding, 8f);
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(8, 6));
    }

    private void PopStyle()
    {
        ImGui.PopStyleVar(5);
        ImGui.PopStyleColor(16);
    }
    #endregion

    #region 顶部横幅
    private void DrawBanner()
    {
        var dl = ImGui.GetWindowDrawList();
        var pos = ImGui.GetCursorScreenPos();
        float w = ImGui.GetContentRegionAvail().X;
        float h = 52;

        // 樱花→薰衣草渐变横幅
        dl.AddRectFilledMultiColor(
            pos, pos + new Vector2(w, h),
            ImGui.ColorConvertFloat4ToU32(Sakura),
            ImGui.ColorConvertFloat4ToU32(Lavender),
            ImGui.ColorConvertFloat4ToU32(Lavender),
            ImGui.ColorConvertFloat4ToU32(Sakura));
        dl.AddRect(pos, pos + new Vector2(w, h), ImGui.ColorConvertFloat4ToU32(CardBorder), 12f);

        // 吉祥物头像
        var wrap = _iconTexture.GetWrapOrDefault();
        if (wrap != null && wrap.Width > 0)
            dl.AddImageRounded(wrap.Handle, pos + new Vector2(6, 6), pos + new Vector2(46, 46),
                Vector2.Zero, Vector2.One, 0xFFFFFFFF, 10f);

        dl.AddText(pos + new Vector2(54, 10), ImGui.ColorConvertFloat4ToU32(Plum), "挖宝会计");
        dl.AddText(pos + new Vector2(54, 30), ImGui.ColorConvertFloat4ToU32(new Vector4(0.35f, 0.25f, 0.42f, 1f)),
            "挖宝数据自动统计");

        ImGui.Dummy(new Vector2(w, h));

        // 折叠按钮（横幅右上）
        ImGui.SetCursorScreenPos(pos + new Vector2(w - 28, 6));
        if (ImGui.Button("-", new Vector2(22, 22)))
            _plugin.CollapseToBall();
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("折叠为悬浮球");
        ImGui.SetCursorScreenPos(pos + new Vector2(0, h + 4));
    }
    #endregion

    #region 总览
    private void DrawOverview()
    {
        // 徽章行
        Pill("地图", _data.MapNum.ToString(), Sakura);
        ImGui.SameLine();
        Pill("绿图", _data.GreenMapNum.ToString(), Mint);
        ImGui.SameLine();
        Pill("洞", _data.PortalNum.ToString(), Sky);
        ImGui.SameLine();
        Pill("底", _data.BottomNum.ToString(), Butter);
        ImGui.SameLine();
        Pill("神殿", _data.TempleNum.ToString(), Lavender);
        ImGui.Spacing();

        // 魔纹率进度条
        float rate = _data.MapNum > 0 ? (float)_data.PortalNum / _data.MapNum : 0;
        ImGui.PushStyleColor(ImGuiCol.FrameBg, new Vector4(0.30f, 0.25f, 0.40f, 1f));
        ImGui.ProgressBar(rate, new Vector2(-1, 18), $"魔纹率 {rate * 100:F1}%");
        ImGui.PopStyleColor();
        ImGui.Spacing();

        DrawCard("金币与盈亏", () =>
        {
            ImGui.Columns(2, "money", false);
            ImGui.SetColumnWidth(0, 190);

            ImGui.TextColored(SubText, "系统金");
            ImGui.TextColored(Butter, $"{_data.Gil:N0} G");
            ImGui.Spacing();
            ImGui.TextColored(SubText, "工资(交易记录)");
            ImGui.TextColored(Sky, $"{_data.WorkMoney:N0} G");

            ImGui.NextColumn();

            double rev = _data.CalculateRevenue(_config);
            double cost = _data.CalculateCost(_config);
            double profit = rev - cost;

            ImGui.TextColored(SubText, "收入 / 成本");
            ImGui.TextColored(TextColor, $"{rev:N0} / {cost:N0} G");
            if (ImGui.IsItemHovered())
            {
                ImGui.BeginTooltip();
                ImGui.Text($"工资支出: {_data.WageCost(_config):N0} G ({(_config.WageModuleEnabled ? "推算" : "交易记录")})");
                ImGui.Text($"传送费: {_data.TeleportCost:N0} G");
                ImGui.Text($"购买地图: {_data.MapPurchaseCost:N0} G");
                if (_config.WageModuleEnabled && _config.AdditionalCost > 0)
                    ImGui.Text($"附加: {_config.AdditionalCost * 10000:N0} G");
                ImGui.Text($"物品加工资: {_data.TotalItemBonus(_config):N0} G");
                ImGui.EndTooltip();
            }
            ImGui.Spacing();
            ImGui.TextColored(SubText, "盈亏");
            if (profit >= 0)
                ImGui.TextColored(GoodGreen, $"+{profit:N0} G");
            else
                ImGui.TextColored(BadRed, $"{profit:N0} G");

            ImGui.Columns(1);
        });

        // 支出录入（传送费/购买地图）
        DrawCard("支出记录", () =>
        {
            ImGui.TextColored(SubText, "传送费(G):");
            ImGui.SameLine();
            ImGui.PushItemWidth(120);
            ImGui.InputDouble("##TpIn", ref _inputTeleport, 100, 500, "%.0f");
            ImGui.PopItemWidth();
            ImGui.SameLine();
            if (ImGui.SmallButton("记录##tp") && _inputTeleport > 0)
            {
                _data.AddTeleportCost(_inputTeleport);
                _inputTeleport = 0;
            }

            ImGui.TextColored(SubText, "买图(G):");
            ImGui.SameLine();
            ImGui.PushItemWidth(120);
            ImGui.InputDouble("##MapIn", ref _inputMapBuy, 1000, 5000, "%.0f");
            ImGui.PopItemWidth();
            ImGui.SameLine();
            if (ImGui.SmallButton("记录##map") && _inputMapBuy > 0)
            {
                _data.AddMapPurchaseCost(_inputMapBuy);
                _inputMapBuy = 0;
            }

            ImGui.Spacing();
            ImGui.TextColored(SubText, $"累计: 传送费 {_data.TeleportCost:N0} G　买图 {_data.MapPurchaseCost:N0} G");
        });

        // 当前副本
        if (!string.IsNullOrEmpty(_data.CurrentDungeon))
        {
            DrawCard("进行中", () =>
            {
                ImGui.TextColored(Sakura, _data.CurrentDungeon);
                if (_data.CurrentPortalFloors.Count > 0)
                {
                    ImGui.TextColored(SubText, "本洞层数:");
                    ImGui.SameLine();
                    ImGui.TextColored(Lavender, string.Join(" → ", _data.CurrentPortalFloors));
                }
                if (_data.CurrentDoorPath.Count > 0)
                {
                    ImGui.TextColored(SubText, "当前选门:");
                    ImGui.SameLine();
                    ImGui.TextColored(Sky, string.Join("-", _data.CurrentDoorPath));
                }
            });
        }

        // 招募信息
        if (!string.IsNullOrEmpty(_data.RecruitmentText))
        {
            DrawCard("招募留言", () =>
            {
                ImGui.TextWrapped(_data.RecruitmentText);
                if (!string.IsNullOrEmpty(_data.RecruitmentLeader))
                    ImGui.TextColored(SubText, $"队长: {_data.RecruitmentLeader}");
            });
        }

        ImGui.TextColored(SubText, $"耗时 {_data.GetDurationDescription()}　已分段 {_config.SavedSnapshots.Count} 次");
    }
    #endregion

    #region 掉落
    private void DrawLoot()
    {
        bool only = _config.LootOnlySpecial;
        if (ImGui.Checkbox("只显示特殊掉落物（物品模块配置的）", ref only))
            _config.LootOnlySpecial = only;
        ImGui.Spacing();

        // 可下滑列表区域
        float h = Math.Max(120, ImGui.GetContentRegionAvail().Y - 46);
        ImGui.BeginChild("LootScroll", new Vector2(0, h), false, ImGuiWindowFlags.None);

        var shown = _data.Items.Where(kv => !only || _config.ItemPrices.ContainsKey(kv.Key)).ToList();
        if (shown.Count == 0)
        {
            ImGui.TextColored(SubText, only ? "暂无特殊掉落记录" : "暂无掉落记录");
        }
        else
        {
            DrawCard("掉落明细", () =>
            {
                if (ImGui.BeginTable("LootAll", 4, ImGuiTableFlags.Borders | ImGuiTableFlags.RowBg | ImGuiTableFlags.SizingFixedFit))
                {
                    ImGui.TableSetupColumn("物品");
                    ImGui.TableSetupColumn("数量");
                    ImGui.TableSetupColumn("单价(G)");
                    ImGui.TableSetupColumn("总价(G)");
                    ImGui.TableHeadersRow();
                    foreach (var kv in shown)
                    {
                        _config.ItemPrices.TryGetValue(kv.Key, out var price);
                        ImGui.TableNextRow();
                        ImGui.TableNextColumn(); ImGui.Text(kv.Key);
                        ImGui.TableNextColumn(); ImGui.Text($"x{kv.Value}");
                        ImGui.TableNextColumn(); ImGui.Text($"{price * 10000:N0}");
                        ImGui.TableNextColumn(); ImGui.Text($"{price * kv.Value * 10000:N0}");
                    }
                    ImGui.EndTable();
                }
                ImGui.Spacing();
                double sum = shown.Sum(kv => kv.Value * (_config.ItemPrices.TryGetValue(kv.Key, out var p) ? p : 0) * 10000);
                ImGui.TextColored(Butter, $"总价值: {sum:N0} G");
            });

            foreach (var key in new[] { "G8", "G10", "G12", "G14", "G15", "G17", "G18", "绿图" })
            {
                if (!_data.Tiers.TryGetValue(key, out var t)) continue;
                var tierShown = t.Items.Where(kv => !only || _config.ItemPrices.ContainsKey(kv.Key)).ToList();
                if (tierShown.Count == 0) continue;
                if (ImGui.CollapsingHeader($"{key} 掉落 ({tierShown.Count}种)"))
                {
                    ImGui.Indent(8);
                    foreach (var kv in tierShown)
                    {
                        ImGui.Bullet();
                        ImGui.TextColored(TextColor, kv.Key);
                        ImGui.SameLine(220);
                        ImGui.TextColored(Sakura, $"x{kv.Value}");
                    }
                    ImGui.Unindent(8);
                }
            }
        }

        ImGui.EndChild();
    }
    #endregion

    #region 路线
    private void DrawRoutes()
    {
        DrawCard("转盘层数", () =>
        {
            if (_data.Floors.Count == 0)
            {
                ImGui.TextColored(SubText, "暂无神殿轮盘记录");
            }
            else
            {
                foreach (var kv in _data.Floors)
                {
                    Pill(kv.Key, kv.Value.ToString(), Lavender);
                    ImGui.SameLine();
                }
                ImGui.NewLine();
            }
        });

        DrawCard("选门路线", () =>
        {
            bool any = false;
            foreach (var kv in _data.Tiers)
            {
                if (kv.Value.DoorRuns.Count == 0) continue;
                any = true;
                ImGui.TextColored(Sky, $"{kv.Key}:");
                ImGui.SameLine(60);
                ImGui.TextWrapped(string.Join(" / ", kv.Value.DoorRuns));
            }
            if (!any) ImGui.TextColored(SubText, "暂无选门记录");
        });

        DrawCard("下底统计", () =>
        {
            bool any = false;
            foreach (var kv in _data.Tiers)
            {
                if (kv.Value.XmBottom == 0 && kv.Value.ZpBottom == 0) continue;
                any = true;
                ImGui.TextColored(TextColor, $"{kv.Key}　选门底 {kv.Value.XmBottom}　转盘底 {kv.Value.ZpBottom}");
            }
            if (!any) ImGui.TextColored(SubText, "暂无下底记录");
        });

        DrawCard("额外怪 (成功/失败)", () =>
        {
            Pill("洋葱", $"{_data.OnionSuccess}/{_data.OnionFail}", Mint);
            ImGui.SameLine();
            Pill("宝团", $"{_data.TuanSuccess}/{_data.TuanFail}", Sky);
            ImGui.SameLine();
            Pill("大象", $"{_data.ElephantSuccess}/{_data.ElephantFail}", Butter);
            ImGui.NewLine();
        });
    }
    #endregion

    #region 历史
    private void DrawHistory()
    {
        // 成果导出
        ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(0.45f, 0.62f, 0.85f, 1f));
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, new Vector4(0.55f, 0.72f, 0.95f, 1f));
        if (ImGui.Button("导出CSV", new Vector2(90, 26))) _plugin.ExportCsv();
        ImGui.PopStyleColor(2);
        ImGui.SameLine();
        ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(0.45f, 0.78f, 0.62f, 1f));
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, new Vector4(0.55f, 0.88f, 0.72f, 1f));
        if (ImGui.Button("导出报表TXT", new Vector2(110, 26))) _plugin.ExportTxt();
        ImGui.PopStyleColor(2);
        ImGui.SameLine();
        if (ImGui.Button("打开目录", new Vector2(90, 26))) _plugin.OpenExportFolder();
        ImGui.Spacing();

        if (_config.SavedSnapshots.Count == 0)
        {
            ImGui.TextColored(SubText, "暂无分段记录");
            return;
        }

        for (int i = _config.SavedSnapshots.Count - 1; i >= Math.Max(0, _config.SavedSnapshots.Count - 10); i--)
        {
            var s = _config.SavedSnapshots[i];
            DrawCard($"#{i + 1}　{s.Time:MM-dd HH:mm}", () =>
            {
                ImGui.TextColored(TextColor, $"{s.MapNum}图　{s.GreenMapNum}绿　{s.PortalNum}洞　{s.BottomNum}底　{s.TempleNum}神殿");
                ImGui.TextColored(s.Profit >= 0 ? GoodGreen : BadRed, $"盈亏 {(s.Profit >= 0 ? "+" : "")}{s.Profit:N0} G");
                if (s.Items.Count > 0)
                    ImGui.TextColored(SubText, string.Join("　", s.Items));
                if (!string.IsNullOrEmpty(s.RouteSummary))
                    ImGui.TextColored(Sky, s.RouteSummary);
            });
        }
    }
    #endregion

    #region 底部按钮
    private void DrawActionRow()
    {
        float btnW = (ImGui.GetContentRegionAvail().X - 24) / 4f;
        float btnH = 30;

        ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(0.45f, 0.62f, 0.85f, 1f));
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, new Vector4(0.55f, 0.72f, 0.95f, 1f));
        if (ImGui.Button("分段", new Vector2(btnW, btnH))) _plugin.SplitSession();
        ImGui.PopStyleColor(2);

        ImGui.SameLine();
        ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(0.45f, 0.78f, 0.62f, 1f));
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, new Vector4(0.55f, 0.88f, 0.72f, 1f));
        if (ImGui.Button("汇报", new Vector2(btnW, btnH))) _plugin.SendResult();
        ImGui.PopStyleColor(2);

        ImGui.SameLine();
        ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(0.85f, 0.55f, 0.62f, 1f));
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, new Vector4(0.95f, 0.65f, 0.72f, 1f));
        if (ImGui.Button("重置", new Vector2(btnW, btnH))) _plugin.ResetSession();
        ImGui.PopStyleColor(2);

        ImGui.SameLine();
        ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(0.62f, 0.50f, 0.80f, 1f));
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, new Vector4(0.72f, 0.60f, 0.90f, 1f));
        if (ImGui.Button("设置", new Vector2(btnW, btnH)))
            _plugin.ToggleSettings();
        ImGui.PopStyleColor(2);
    }
    #endregion

    #region 工具
    /// <summary>圆角胶囊徽章</summary>
    private void Pill(string label, string value, Vector4 color)
    {
        var dl = ImGui.GetWindowDrawList();
        var pos = ImGui.GetCursorScreenPos();
        string text = $"{label} {value}";
        var ts = ImGui.CalcTextSize(text);
        var size = ts + new Vector2(16, 6);
        dl.AddRectFilled(pos, pos + size, ImGui.ColorConvertFloat4ToU32(new Vector4(color.X, color.Y, color.Z, 0.22f)), 10f);
        dl.AddRect(pos, pos + size, ImGui.ColorConvertFloat4ToU32(new Vector4(color.X, color.Y, color.Z, 0.6f)), 10f);
        dl.AddText(pos + new Vector2(8, 3), ImGui.ColorConvertFloat4ToU32(color), text);
        ImGui.Dummy(size);
    }

    /// <summary>圆角卡片（drawlist通道，高度自适应）</summary>
    private void DrawCard(string title, Action drawContent)
    {
        var dl = ImGui.GetWindowDrawList();
        var start = ImGui.GetCursorScreenPos();
        float width = ImGui.GetContentRegionAvail().X;

        dl.ChannelsSplit(2);
        dl.ChannelsSetCurrent(1);

        ImGui.Indent(6);
        ImGui.TextColored(Sakura, title);
        ImGui.Separator();
        ImGui.Spacing();
        drawContent();
        ImGui.Spacing();
        ImGui.Unindent(6);

        var end = ImGui.GetCursorScreenPos();

        dl.ChannelsSetCurrent(0);
        var min = start - new Vector2(6, 4);
        var max = new Vector2(start.X + width + 6, end.Y + 4);
        dl.AddRectFilled(min, max, ImGui.ColorConvertFloat4ToU32(CardBg), 10f);
        dl.AddRect(min, max, ImGui.ColorConvertFloat4ToU32(CardBorder), 10f);
        dl.ChannelsMerge();

        ImGui.Spacing();
    }
    #endregion

    public void Dispose() { }
}
