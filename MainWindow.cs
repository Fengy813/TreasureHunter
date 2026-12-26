using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;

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
    private readonly ITextureProvider _tex;
    private readonly IUiBuilder _ui;

    // 自定义头像缓存
    private string _avatarCached = "\0";
    private ISharedImmediateTexture? _avatarTex;

    // 支出录入临时输入
    private double _inputTeleport;
    private double _inputMapBuy;

    // 引导与重置确认
    private int _guideStep;
    private bool _guideOpened;
    private bool _resetExport;
    private bool _histResetPending;
    private string? _diceResult;
    private readonly List<string> _diceRolls = new();

    /// <summary>重看新手引导</summary>
    public void RestartGuide()
    {
        _guideStep = 0;
        _guideOpened = false;
    }

    // 主题色（每帧按配置刷新）
    private Vector4 BgColor, CardBg, CardBorder;
    private Vector4 Sakura, Lavender, Mint, Butter, Sky, Plum;
    private Vector4 TextColor, SubText, GoodGreen, BadRed;
    private Vector4 Btn, BtnHover, BtnActive, FrameBg, FrameHover, TitleBg;
    private Vector4 Tab, TabHover, TabActive, Header, HeaderHover, HeaderActive;
    private Vector4 BannerA, BannerB;
    private int _appliedTheme = -1;
    private float WR, FR, CR, TR, FontMul;
    private Vector2 SpacingV;
    private int BannerStyle;
    private bool MonoNumbers;

    /// <summary>整体缩放系数（自动分辨率或手动）</summary>
    private float U => _config.AutoUiScale
        ? Math.Clamp(ImGui.GetIO().DisplaySize.Y / 1080f, 0.8f, 2.5f)
        : Math.Clamp(_config.UiScale, 0.75f, 2.0f);

    private float FontEff => _config.FontScale
        * (_config.AutoFontScale ? Math.Clamp(ImGui.GetIO().DisplaySize.Y / 1080f, 0.8f, 2.5f) : 1f)
        * FontMul;

    private ISharedImmediateTexture ResolveAvatar()
    {
        var path = _config.AvatarPath;
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            _avatarCached = "";
            _avatarTex = null;
            return _iconTexture;
        }
        if (_avatarCached != path)
        {
            _avatarCached = path;
            _avatarTex = _tex.GetFromFile(path);
        }
        return _avatarTex ?? _iconTexture;
    }

    /// <summary>数字文本（主题要求时用等宽字体）</summary>
    private void NumText(Vector4 col, string text)
    {
        if (MonoNumbers)
        {
            using (_ui.MonoFontHandle.Push())
                ImGui.TextColored(col, text);
        }
        else
        {
            ImGui.TextColored(col, text);
        }
    }

    private void ApplyTheme()
    {
        _appliedTheme = _config.Theme;
        var t = ThemePalette.Get(_config.Theme);
        t.ApplyOverrides(_config.TextColors);
        BgColor = t.WindowBg; CardBg = t.CardBg; CardBorder = t.CardBorder;
        Sakura = t.Accent; Lavender = t.Accent2; Mint = t.Good; Butter = t.Warn; Sky = t.Info;
        Plum = t.BannerText; TextColor = t.Text; SubText = t.Sub; GoodGreen = t.Good; BadRed = t.Bad;
        Btn = t.Button; BtnHover = t.ButtonHover; BtnActive = t.ButtonActive;
        FrameBg = t.FrameBg; FrameHover = t.FrameHover; TitleBg = t.TitleBg;
        Tab = t.Tab; TabHover = t.TabHover; TabActive = t.TabActive;
        Header = t.Header; HeaderHover = t.HeaderHover; HeaderActive = t.HeaderActive;
        BannerA = t.BannerA; BannerB = t.BannerB;
        WR = t.WindowRounding; FR = t.FrameRounding; CR = t.ChildRounding; TR = t.TabRounding;
        SpacingV = t.Spacing; BannerStyle = t.BannerStyle; FontMul = t.FontMul; MonoNumbers = t.MonoNumbers;
    }

    public MainWindow(Plugin plugin, Configuration config, TreasureData data, ISharedImmediateTexture iconTexture, ITextureProvider tex, IUiBuilder ui)
        : base("挖宝会计 ##TreasureHunter",
               ImGuiWindowFlags.NoCollapse)
    {
        _plugin = plugin;
        _config = config;
        _data = data;
        _iconTexture = iconTexture;
        _tex = tex;
        _ui = ui;
        _inputTeleport = config.LastTeleportInput;
        _inputMapBuy = config.LastMapInput;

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
        ApplyTheme();
        ImGui.SetWindowFontScale(FontEff);
        PushStyle();

        DrawBanner();
        ImGui.Spacing();

        // 主操作置顶，免滚动可达
        DrawActionRow();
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
            if (ImGui.BeginTabItem("样本"))
            {
                ImGui.Spacing();
                DrawSamples();
                ImGui.EndTabItem();
            }
            ImGui.EndTabBar();
        }

        DrawModals();

        PopStyle();
    }

    #region 弹窗（重置确认 / 新手引导）
    private void DrawModals()
    {
        // 重置二次确认
        if (_plugin.ResetPending) ImGui.OpenPopup("重置确认##th");
        if (ImGui.BeginPopupModal("重置确认##th", ImGuiWindowFlags.AlwaysAutoResize))
        {
            ImGui.TextColored(BadRed, "将清空当前段全部统计数据！");
            ImGui.TextColored(SubText, "分段历史不受影响。建议先分段或导出。");
            ImGui.Checkbox("重置前自动导出CSV", ref _resetExport);
            ImGui.Spacing();
            if (ImGui.Button("确认重置", new Vector2(100 * U, 26 * U)))
            {
                _plugin.ConfirmReset(_resetExport);
                ImGui.CloseCurrentPopup();
            }
            ImGui.SameLine();
            if (ImGui.Button("取消", new Vector2(80 * U, 26 * U)))
            {
                _plugin.CancelReset();
                ImGui.CloseCurrentPopup();
            }
            ImGui.EndPopup();
        }

        // 历史重置二次确认
        if (_histResetPending) ImGui.OpenPopup("重置历史##th");
        if (ImGui.BeginPopupModal("重置历史##th", ImGuiWindowFlags.AlwaysAutoResize))
        {
            ImGui.TextColored(BadRed, "将清空全部分段历史记录！");
            ImGui.TextColored(SubText, "建议先导出CSV。当前段数据不受影响。");
            ImGui.Spacing();
            if (ImGui.Button("确认清空", new Vector2(100 * U, 26 * U)))
            {
                _config.SavedSnapshots.Clear();
                _plugin.SaveConfig();
                _histResetPending = false;
                ImGui.CloseCurrentPopup();
            }
            ImGui.SameLine();
            if (ImGui.Button("取消", new Vector2(80 * U, 26 * U)))
            {
                _histResetPending = false;
                ImGui.CloseCurrentPopup();
            }
            ImGui.EndPopup();
        }

        // 首_run 引导
        if (!_config.GuideDone && IsOpen)
        {
            if (!_guideOpened)
            {
                _guideOpened = true;
                ImGui.OpenPopup("新手引导##th");
            }
            if (ImGui.BeginPopupModal("新手引导##th", ImGuiWindowFlags.AlwaysAutoResize))
            {
                string[] steps =
                {
                    "① 总览页：地图/魔纹/下底/系统金自动统计，金币精确到个位；盈亏悬停看明细；底部可暂停/开始计时。",
                    "② 顶部按钮：分段=保存本段战绩；汇报=生成报表（有邮差自动发小队）；重置需二次确认；历史页可导出CSV/TXT与重置历史。",
                    "③ 悬浮球：悬停看盈亏；单击展开、拖动移动、滚轮调大小、双击复位、靠边吸附；设置→外观可换头像（方形自动裁圆）。",
                    "④ 设置：三主题仅改配色；八级文字颜色自由调；物品两行排版+横向滚动；Universalis自动估值可锁定手动价；买图自动记录与结果预测在模块/预测页开关。",
                };
                ImGui.TextColored(Sakura, $"新手引导 {_guideStep + 1}/4");
                ImGui.Spacing();
                ImGui.PushTextWrapPos(360 * U);
                ImGui.TextWrapped(steps[_guideStep]);
                ImGui.PopTextWrapPos();
                ImGui.Spacing();
                if (UiUtil.Button(_guideStep < 3 ? "下一步" : "开始使用", U))
                {
                    if (_guideStep < 3) _guideStep++;
                    else
                    {
                        _config.GuideDone = true;
                        _plugin.SaveConfig();
                        ImGui.CloseCurrentPopup();
                    }
                }
                ImGui.SameLine();
                if (UiUtil.Button("跳过", U))
                {
                    _config.GuideDone = true;
                    _plugin.SaveConfig();
                    ImGui.CloseCurrentPopup();
                }
                ImGui.EndPopup();
            }
        }
    }
    #endregion

    #region 样式
    private void PushStyle()
    {
        ImGui.PushStyleColor(ImGuiCol.WindowBg, BgColor);
        ImGui.PushStyleColor(ImGuiCol.ChildBg, CardBg);
        ImGui.PushStyleColor(ImGuiCol.Border, CardBorder);
        ImGui.PushStyleColor(ImGuiCol.Button, Btn);
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, BtnHover);
        ImGui.PushStyleColor(ImGuiCol.ButtonActive, BtnActive);
        ImGui.PushStyleColor(ImGuiCol.FrameBg, FrameBg);
        ImGui.PushStyleColor(ImGuiCol.FrameBgHovered, FrameHover);
        ImGui.PushStyleColor(ImGuiCol.TitleBgActive, TitleBg);
        ImGui.PushStyleColor(ImGuiCol.Tab, Tab);
        ImGui.PushStyleColor(ImGuiCol.TabHovered, TabHover);
        ImGui.PushStyleColor(ImGuiCol.TabActive, TabActive);
        ImGui.PushStyleColor(ImGuiCol.Header, Header);
        ImGui.PushStyleColor(ImGuiCol.HeaderHovered, HeaderHover);
        ImGui.PushStyleColor(ImGuiCol.HeaderActive, HeaderActive);
        ImGui.PushStyleColor(ImGuiCol.PlotHistogram, Sakura);
        ImGui.PushStyleColor(ImGuiCol.CheckMark, Sakura);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowRounding, WR);
        ImGui.PushStyleVar(ImGuiStyleVar.FrameRounding, FR);
        ImGui.PushStyleVar(ImGuiStyleVar.ChildRounding, CR);
        ImGui.PushStyleVar(ImGuiStyleVar.TabRounding, TR);
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, SpacingV);
    }

    private void PopStyle()
    {
        ImGui.PopStyleVar(5);
        ImGui.PopStyleColor(17);
    }
    #endregion

    #region 顶部横幅
    private void DrawBanner()
    {
        var dl = ImGui.GetWindowDrawList();
        var pos = ImGui.GetCursorScreenPos();
        float w = ImGui.GetContentRegionAvail().X;
        float h = 52 * U;

        if (BannerStyle == 1)
        {
            // 平直风格（保留分支，当前主题未启用）
            dl.AddRectFilled(pos, pos + new Vector2(w, h), ImGui.ColorConvertFloat4ToU32(BannerA), WR);
            dl.AddRectFilled(pos, pos + new Vector2(4 * U, h), ImGui.ColorConvertFloat4ToU32(Sakura));
            dl.AddRect(pos, pos + new Vector2(w, h), ImGui.ColorConvertFloat4ToU32(CardBorder), WR);
        }
        else
        {
            // FF14：金铜渐变横幅
            dl.AddRectFilledMultiColor(
                pos, pos + new Vector2(w, h),
                ImGui.ColorConvertFloat4ToU32(BannerA),
                ImGui.ColorConvertFloat4ToU32(BannerB),
                ImGui.ColorConvertFloat4ToU32(BannerB),
                ImGui.ColorConvertFloat4ToU32(BannerA));
            dl.AddRect(pos, pos + new Vector2(w, h), ImGui.ColorConvertFloat4ToU32(CardBorder), WR);
        }

        // 头像（支持自定义）
        var wrap = ResolveAvatar().GetWrapOrDefault();
        if (wrap != null && wrap.Width > 0)
            AvatarUtil.DrawRounded(dl, wrap, pos + new Vector2(6 * U, 6 * U), 40 * U, CR);

        dl.AddText(pos + new Vector2(54 * U, 10 * U), ImGui.ColorConvertFloat4ToU32(Plum), "挖宝会计");
        dl.AddText(pos + new Vector2(54 * U, 30 * U), ImGui.ColorConvertFloat4ToU32(SubText),
            "挖宝数据自动统计");

        ImGui.Dummy(new Vector2(w, h));

        // 折叠按钮（横幅右上）
        ImGui.SetCursorScreenPos(pos + new Vector2(w - 28 * U, 6 * U));
        if (ImGui.Button("-", new Vector2(22 * U, 22 * U)))
            _plugin.CollapseToBall();
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("折叠为悬浮球");
        ImGui.SetCursorScreenPos(pos + new Vector2(0, h + 4 * U));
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
        ImGui.PushStyleColor(ImGuiCol.FrameBg, FrameBg);
        ImGui.ProgressBar(rate, new Vector2(-1, 18 * U), $"魔纹率 {rate * 100:F1}%");
        ImGui.PopStyleColor();
        ImGui.Spacing();

        DrawCard("金币与盈亏", () =>
        {
            ImGui.Columns(2, "money", false);
            ImGui.SetColumnWidth(0, 190 * U);

            ImGui.TextColored(SubText, "系统金");
            NumText(Butter, $"{_data.Gil:N0} G");
            ImGui.Spacing();
            ImGui.TextColored(SubText, "工资(交易记录)");
            NumText(Sky, $"{_data.WorkMoney:N0} G");

            ImGui.NextColumn();

            double rev = _data.CalculateRevenue(_config);
            double cost = _data.CalculateCost(_config);
            double profit = rev - cost;

            ImGui.TextColored(SubText, "收入 / 成本");
            NumText(TextColor, $"{rev:N0} / {cost:N0} G");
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
                NumText(GoodGreen, $"+{profit:N0} G");
            else
                NumText(BadRed, $"{profit:N0} G");

            ImGui.Columns(1);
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

        // 支出录入（传送费/购买地图）——折叠收纳，保持总览简洁
        if (ImGui.CollapsingHeader("支出记录（传送/买图）"))
        {
            ImGui.Indent(8 * U);
            ImGui.TextColored(SubText, "传送费(G):");
            ImGui.SameLine();
            UiUtil.InputDouble("##TpIn", ref _inputTeleport, "%.0f", 110 * U, U, 100, 500);
            ImGui.SameLine();
            if (ImGui.SmallButton("记录##tp") && _inputTeleport > 0)
            {
                _config.LastTeleportInput = _inputTeleport;
                _data.AddTeleportCost(_inputTeleport);
                _inputTeleport = 0;
            }

            ImGui.TextColored(SubText, "买图(G):");
            ImGui.SameLine();
            UiUtil.InputDouble("##MapIn", ref _inputMapBuy, "%.0f", 110 * U, U, 1000, 5000);
            ImGui.SameLine();
            if (ImGui.SmallButton("记录##map") && _inputMapBuy > 0)
            {
                _config.LastMapInput = _inputMapBuy;
                _data.AddMapPurchaseCost(_inputMapBuy);
                _inputMapBuy = 0;
            }

            ImGui.Spacing();
            ImGui.TextColored(SubText, $"累计: 传送费 {_data.TeleportCost:N0} G　买图 {_data.MapPurchaseCost:N0} G");
            ImGui.Unindent(8 * U);
        }

        if (ImGui.SmallButton(_data.TimerRunning ? "暂停计时" : "开始计时"))
            _data.ToggleTimer();
        ImGui.SameLine();
        ImGui.TextColored(SubText, $"耗时 {_data.GetDurationDescription()}（{(_data.TimerRunning ? "计时中" : "已暂停")}）　已分段 {_config.SavedSnapshots.Count} 次");
    }
    #endregion

    #region 掉落
    private void DrawLoot()
    {
        bool only = _config.LootOnlySpecial;
        if (ImGui.Checkbox("只显示特殊掉落物（物品模块配置的）", ref only))
            _config.LootOnlySpecial = only;
        ImGui.Spacing();

        DrawCard("特殊掉落物", () =>
        {
            var sp = _data.Items.Where(kv => _config.IsSpecial(kv.Key)).ToList();
            if (sp.Count == 0) ImGui.TextColored(SubText, "暂无特殊掉落记录");
            foreach (var kv in sp)
            {
                ImGui.Bullet();
                ImGui.TextColored(TextColor, kv.Key);
                ImGui.SameLine(220 * U);
                ImGui.TextColored(Sakura, $"x{kv.Value}");
            }
        });

        // 可下滑列表区域
        float h = Math.Max(120 * U, ImGui.GetContentRegionAvail().Y - 46 * U);
        ImGui.BeginChild("LootScroll", new Vector2(0, h), false, ImGuiWindowFlags.None);

        var shown = _data.Items.Where(kv => !only || _config.IsSpecial(kv.Key)).ToList();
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
                        var price = TreasureData.PriceOf(_config, kv.Key);
                        ImGui.TableNextRow();
                        ImGui.TableNextColumn(); ImGui.Text(kv.Key);
                        ImGui.TableNextColumn(); ImGui.Text($"x{kv.Value}");
                        ImGui.TableNextColumn(); ImGui.Text($"{price * 10000:N0}");
                        ImGui.TableNextColumn(); ImGui.Text($"{price * kv.Value * 10000:N0}");
                    }
                    ImGui.EndTable();
                }
                ImGui.Spacing();
                double sum = shown.Sum(kv => kv.Value * TreasureData.PriceOf(_config, kv.Key) * 10000);
                ImGui.TextColored(Butter, $"总价值: {sum:N0} G");
            });

            foreach (var key in new[] { "G8", "G10", "G12", "G14", "G15", "G17", "G18", "绿图" })
            {
                if (!_data.Tiers.TryGetValue(key, out var t)) continue;
                var tierShown = t.Items.Where(kv => !only || _config.IsSpecial(kv.Key)).ToList();
                if (tierShown.Count == 0) continue;
                if (ImGui.CollapsingHeader($"{key} 掉落 ({tierShown.Count}种)"))
                {
                    ImGui.Indent(8);
                    foreach (var kv in tierShown)
                    {
                        ImGui.Bullet();
                        ImGui.TextColored(TextColor, kv.Key);
                        ImGui.SameLine(220 * U);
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
                ImGui.SameLine(60 * U);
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
        ImGui.PushStyleColor(ImGuiCol.Button, Sky);
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, Sky);
        if (ImGui.Button("导出CSV", new Vector2(90 * U, 26 * U))) _plugin.ExportCsv();
        ImGui.PopStyleColor(2);
        ImGui.SameLine();
        ImGui.PushStyleColor(ImGuiCol.Button, Mint);
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, Mint);
        if (ImGui.Button("导出报表TXT", new Vector2(110 * U, 26 * U))) _plugin.ExportTxt();
        ImGui.PopStyleColor(2);
        ImGui.SameLine();
        if (ImGui.Button("打开目录", new Vector2(90 * U, 26 * U))) _plugin.OpenExportFolder();
        ImGui.SameLine();
        ImGui.PushStyleColor(ImGuiCol.Button, BadRed);
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, BadRed);
        if (ImGui.Button("重置历史", new Vector2(90 * U, 26 * U))) _histResetPending = true;
        ImGui.PopStyleColor(2);
        ImGui.Spacing();

        // 事件日志（折叠 + 滚动，上限2000条）
        if (ImGui.CollapsingHeader($"事件日志 ({_data.Events.Count})"))
        {
            ImGui.BeginChild("EventLog", new Vector2(0, 200 * U), true);
            for (int i = _data.Events.Count - 1; i >= Math.Max(0, _data.Events.Count - 200); i--)
            {
                var e = _data.Events[i];
                ImGui.TextColored(SubText, $"[{e.Time:HH:mm:ss}] {e.Description}");
            }
            ImGui.EndChild();
        }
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

    #region 样本
    private static string DoorName(int d) => d == 1 ? "左" : d == 2 ? "中" : "右";

    private void DrawSamples()
    {
        DrawCard("选门骰子", () =>
        {
            if (UiUtil.Button("左/右 二选一", U))
            {
                _diceResult = _plugin.RollDiceAndSend(2);
                _diceRolls.Insert(0, _diceResult);
                while (_diceRolls.Count > 10) _diceRolls.RemoveAt(_diceRolls.Count - 1);
            }
            ImGui.SameLine();
            if (UiUtil.Button("左/中/右 三选一", U))
            {
                _diceResult = _plugin.RollDiceAndSend(3);
                _diceRolls.Insert(0, _diceResult);
                while (_diceRolls.Count > 10) _diceRolls.RemoveAt(_diceRolls.Count - 1);
            }
            ImGui.Spacing();
            ImGui.TextColored(Sakura, $"本次: {_diceResult ?? "—"}");
            ImGui.TextColored(SubText, "最近: " + string.Join(" ", _diceRolls));
        });

        DrawCard("选门记录（仅选门图）", () =>
        {
            var tier = _data.CurrentTier;
            bool inDoor = TreasureData.IsDoorTier(tier);
            ImGui.TextColored(SubText, inDoor
                ? $"当前层: {tier}　点击你实际选的门："
                : "当前不在选门图（G8/G10/G12/G14/G17/绿图）");
            ImGui.BeginDisabled(!inDoor);
            if (UiUtil.Button("左", U)) _plugin.Samples.ChooseDoor(1, tier);
            ImGui.SameLine();
            if (UiUtil.Button("中", U)) _plugin.Samples.ChooseDoor(2, tier);
            ImGui.SameLine();
            if (UiUtil.Button("右", U)) _plugin.Samples.ChooseDoor(3, tier);
            ImGui.EndDisabled();
            var p = _plugin.Samples.Pending;
            if (p != null)
                ImGui.TextColored(Butter, $"待判定: {p.Tier} {DoorName(p.Door)}（聊天自动判定成败）");
        });

        DrawCard("本地样本统计", () =>
        {
            if (ImGui.BeginTable("LocalSamples", 5, ImGuiTableFlags.Borders | ImGuiTableFlags.RowBg | ImGuiTableFlags.SizingFixedFit))
            {
                ImGui.TableSetupColumn("层");
                ImGui.TableSetupColumn("门");
                ImGui.TableSetupColumn("成功");
                ImGui.TableSetupColumn("失败");
                ImGui.TableSetupColumn("成功率");
                ImGui.TableHeadersRow();
                foreach (var (t, d, s, f) in _plugin.Samples.LocalStats())
                {
                    ImGui.TableNextRow();
                    ImGui.TableNextColumn(); ImGui.Text(t);
                    ImGui.TableNextColumn(); ImGui.Text(DoorName(d));
                    ImGui.TableNextColumn(); ImGui.Text(s.ToString());
                    ImGui.TableNextColumn(); ImGui.Text(f.ToString());
                    ImGui.TableNextColumn(); ImGui.Text(s + f == 0 ? "-" : $"{(double)s / (s + f) * 100:F0}%");
                }
                ImGui.EndTable();
            }
        });

        DrawCard("线上样本库（所有使用者）", () =>
        {
            ImGui.TextColored(SubText, $"状态: {_plugin.Samples.Status}" +
                (_plugin.Samples.OnlineTime != default ? $"　更新于 {_plugin.Samples.OnlineTime:HH:mm:ss}" : ""));
            if (UiUtil.Button("上传本地样本", U)) _ = _plugin.Samples.UploadAsync();
            ImGui.SameLine();
            if (UiUtil.Button("拉取线上统计", U)) _ = _plugin.Samples.FetchAsync();
            if (string.IsNullOrWhiteSpace(_config.SampleServerUrl))
            {
                ImGui.TextColored(SubText, "未配置线上地址（设置→模块），当前仅本地统计");
            }
            else if (_plugin.Samples.Online.Count > 0)
            {
                if (ImGui.BeginTable("OnlineSamples", 5, ImGuiTableFlags.Borders | ImGuiTableFlags.RowBg | ImGuiTableFlags.SizingFixedFit))
                {
                    ImGui.TableSetupColumn("层");
                    ImGui.TableSetupColumn("门");
                    ImGui.TableSetupColumn("成功");
                    ImGui.TableSetupColumn("失败");
                    ImGui.TableSetupColumn("成功率");
                    ImGui.TableHeadersRow();
                    foreach (var r in _plugin.Samples.Online)
                    {
                        ImGui.TableNextRow();
                        ImGui.TableNextColumn(); ImGui.Text(r.Tier);
                        ImGui.TableNextColumn(); ImGui.Text(DoorName(r.Door));
                        ImGui.TableNextColumn(); ImGui.Text(r.Succ.ToString());
                        ImGui.TableNextColumn(); ImGui.Text(r.Fail.ToString());
                        ImGui.TableNextColumn(); ImGui.Text(r.Succ + r.Fail == 0 ? "-" : $"{(double)r.Succ / (r.Succ + r.Fail) * 100:F0}%");
                    }
                    ImGui.EndTable();
                }
            }
        });
    }
    #endregion

    #region 底部按钮
    private void DrawActionRow()
    {
        float btnW = (ImGui.GetContentRegionAvail().X - 24 * U) / 4f;
        float btnH = 30 * U;

        ImGui.PushStyleColor(ImGuiCol.Button, Sky);
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, Sky);
        if (ImGui.Button("分段", new Vector2(btnW, btnH))) _plugin.SplitSession();
        ImGui.PopStyleColor(2);

        ImGui.SameLine();
        ImGui.PushStyleColor(ImGuiCol.Button, Mint);
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, Mint);
        if (ImGui.Button("汇报", new Vector2(btnW, btnH))) _plugin.SendResult();
        ImGui.PopStyleColor(2);

        ImGui.SameLine();
        ImGui.PushStyleColor(ImGuiCol.Button, BadRed);
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, BadRed);
        if (ImGui.Button("重置", new Vector2(btnW, btnH))) _plugin.ResetSession();
        ImGui.PopStyleColor(2);

        ImGui.SameLine();
        ImGui.PushStyleColor(ImGuiCol.Button, Lavender);
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, Lavender);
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
        var labelTs = ImGui.CalcTextSize(label);
        var valueTs = ImGui.CalcTextSize(value);
        float spaceW = ImGui.CalcTextSize(" ").X;
        var size = new Vector2(labelTs.X + spaceW + valueTs.X + 16 * U, Math.Max(labelTs.Y, valueTs.Y) + 6 * U);
        dl.AddRectFilled(pos, pos + size, ImGui.ColorConvertFloat4ToU32(new Vector4(color.X, color.Y, color.Z, 0.22f)), CR);
        dl.AddRect(pos, pos + size, ImGui.ColorConvertFloat4ToU32(new Vector4(color.X, color.Y, color.Z, 0.6f)), CR);
        dl.AddText(pos + new Vector2(8 * U, 3 * U), ImGui.ColorConvertFloat4ToU32(color), label);
        var vpos = pos + new Vector2(8 * U + labelTs.X + spaceW, 3 * U);
        if (MonoNumbers)
        {
            using (_ui.MonoFontHandle.Push())
                dl.AddText(vpos, ImGui.ColorConvertFloat4ToU32(color), value);
        }
        else
        {
            dl.AddText(vpos, ImGui.ColorConvertFloat4ToU32(color), value);
        }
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
