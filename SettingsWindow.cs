using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.ImGuiFileDialog;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin.Services;

namespace TreasureHunter;

/// <summary>
/// 设置窗口 - 外观(主题/头像/缩放/字号) / 物品 / 工资 / 模块 / 发送
/// </summary>
public class SettingsWindow : Window, IDisposable
{
    private readonly Configuration _config;
    private readonly Plugin _plugin;
    private readonly ITextureProvider _tex;
    private readonly ISharedImmediateTexture _defaultIcon;
    private readonly PriceService _prices;
    private readonly FileDialogManager _fileDialog = new();

    private string _avatarInput = "";
    private string _avatarCached = "\0";
    private ISharedImmediateTexture? _avatarTex;

    // 主题色（每帧按配置刷新）
    private Vector4 BgColor, CardBg, Sakura, Lavender, Mint, Sky, TextColor, SubText, GoodGreen, BadRed;
    private Vector4 CardBorder;
    private ThemePalette _pal = ThemePalette.Get(0);
    private int _stylePushed;
    private Vector4 Btn, BtnHover, BtnActive, FrameBg, FrameHover, Tab, TabHover, TabActive;
    private float WR, FR, CR, TR, FontMul;
    private Vector2 SpacingV;
    private int _appliedTheme = -1;

    private float U => _config.AutoUiScale
        ? Math.Clamp(ImGui.GetIO().DisplaySize.Y / 1080f, 0.8f, 2.5f)
        : Math.Clamp(_config.UiScale, 0.75f, 2.0f);

    private float FontEff => _config.FontScale
        * (_config.AutoFontScale ? Math.Clamp(ImGui.GetIO().DisplaySize.Y / 1080f, 0.8f, 2.5f) : 1f)
        * FontMul;

    public SettingsWindow(Plugin plugin, Configuration config, ITextureProvider tex, ISharedImmediateTexture defaultIcon, PriceService prices)
        : base("挖宝会计 - 设置 ##TreasureHunterSettings",
               ImGuiWindowFlags.None)
    {
        _plugin = plugin;
        _config = config;
        _tex = tex;
        _defaultIcon = defaultIcon;
        _prices = prices;
        _avatarInput = config.AvatarPath;

        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(440, 400),
            MaximumSize = new Vector2(1000, 1400)
        };

        ShowCloseButton = true;
    }

    /// <summary>标题栏叉掉 → 同步配置标志</summary>
    public override void OnClose()
    {
        _config.SettingsWindowVisible = false;
    }

    private void ApplyTheme()
    {
        _appliedTheme = _config.Theme;
        var t = ThemePalette.Get(_config.Theme);
        t.ApplyOverrides(_config.TextColors);
        _pal = t;
        BgColor = t.WindowBg; CardBg = t.CardBg;
        CardBorder = t.CardBorder;
        Sakura = t.Accent; Lavender = t.Accent2; Mint = t.Good; Sky = t.Info;
        TextColor = t.Text; SubText = t.Sub; GoodGreen = t.Good; BadRed = t.Bad;
        Btn = t.Button; BtnHover = t.ButtonHover; BtnActive = t.ButtonActive;
        FrameBg = t.FrameBg; FrameHover = t.FrameHover;
        Tab = t.Tab; TabHover = t.TabHover; TabActive = t.TabActive;
        WR = t.WindowRounding; FR = t.FrameRounding; CR = t.ChildRounding; TR = t.TabRounding;
        SpacingV = t.Spacing; FontMul = t.FontMul;
    }

    private ISharedImmediateTexture ResolveAvatar()
    {
        var path = _config.AvatarPath;
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            _avatarCached = "";
            _avatarTex = null;
            return _defaultIcon;
        }
        if (_avatarCached != path)
        {
            _avatarCached = path;
            _avatarTex = _tex.GetFromFile(path);
        }
        return _avatarTex ?? _defaultIcon;
    }

    /// <summary>Begin 之前推送全量主题</summary>
    public override void PreDraw()
    {
        ApplyTheme();
        PushStyle();
        base.PreDraw();
    }

    public override void PostDraw()
    {
        PopStyle();
        base.PostDraw();
    }

    public override void Draw()
    {
        ImGui.SetWindowFontScale(FontEff);

        ImGui.TextColored(TextColor, "挖宝会计 · 设置");
        ImGui.Spacing();

        if (ImGui.BeginTabBar("SettingsTabs"))
        {
            if (ImGui.BeginTabItem("外观"))
            {
                ImGui.Spacing();
                DrawAppearanceSettings();
                ImGui.EndTabItem();
            }
            if (ImGui.BeginTabItem("物品"))
            {
                ImGui.Spacing();
                DrawItemPriceSettings();
                ImGui.EndTabItem();
            }
            if (ImGui.BeginTabItem("工资"))
            {
                ImGui.Spacing();
                DrawWageSettings();
                ImGui.EndTabItem();
            }
            if (ImGui.BeginTabItem("模块"))
            {
                ImGui.Spacing();
                DrawModuleToggles();
                ImGui.EndTabItem();
            }
            if (ImGui.BeginTabItem("消息"))
            {
                ImGui.Spacing();
                DrawMessageSettings();
                ImGui.EndTabItem();
            }
            if (ImGui.BeginTabItem("查询"))
            {
                ImGui.Spacing();
                DrawQuerySettings();
                ImGui.EndTabItem();
            }
            ImGui.EndTabBar();
        }

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Spacing();

        if (ImGui.Button("保存设置", new Vector2(110 * U, 28 * U)))
            _plugin.SaveConfig();

        ImGui.SameLine();
        ImGui.TextColored(SubText, "修改即时生效，保存后下次启动仍保留");

        _fileDialog.Draw();
    }

    #region 样式
    private void PushStyle()
    {
        _stylePushed = UiUtil.PushFullTheme(_pal);
    }

    private void PopStyle()
    {
        UiUtil.PopFullTheme(_stylePushed);
    }
    #endregion

    private void DrawAppearanceSettings()
    {
        ImGui.TextColored(TextColor, "主题");
        string[] themes = { "主题1", "主题2", "主题3" };
        int theme = Math.Clamp(_config.Theme, 0, 2);
        ImGui.PushItemWidth(200 * U);
        if (ImGui.Combo("##Theme", ref theme, themes, themes.Length))
            _config.Theme = theme;
        ImGui.PopItemWidth();
        ImGui.TextColored(SubText, "主题仅改变配色，不影响字体/分辨率/字号等布局");
        ImGui.Spacing();
        if (ImGui.CollapsingHeader("文字颜色分级自定义"))
        {
            ImGui.Indent(8 * U);
            var levels = new (string key, string label)[]
            {
                ("accent", "标题/强调"), ("text", "正文"), ("sub", "次级文字"),
                ("good", "盈利"), ("bad", "亏损"), ("info", "信息"),
                ("warn", "警示"), ("banner", "横幅文字"),
            };
            foreach (var (key, label) in levels)
            {
                var cur = LevelColor(key);
                if (ImGui.ColorEdit4($"{label}##{key}", ref cur, ImGuiColorEditFlags.NoAlpha))
                    _config.TextColors[key] = new[] { cur.X, cur.Y, cur.Z, cur.W };
            }
            if (ImGui.SmallButton("恢复主题默认"))
                _config.TextColors.Clear();
            ImGui.Unindent(8 * U);
        }
        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Spacing();

        ImGui.TextColored(TextColor, "自定义头像");
        UiUtil.InputText("##AvatarPath", ref _avatarInput, 260, 160 * U, U);
        ImGui.SameLine();
        if (ImGui.Button("选择文件", new Vector2(80 * U, 24 * U)))
        {
            _fileDialog.OpenFileDialog("选择头像图片", "图片{.png,.jpg,.jpeg,.webp}", (ok, path) =>
            {
                if (ok && !string.IsNullOrEmpty(path))
                    PersistAvatar(path);
            });
        }
        ImGui.SameLine();
        if (ImGui.Button("应用", new Vector2(60 * U, 24 * U)))
        {
            if (File.Exists(_avatarInput)) PersistAvatar(_avatarInput);
        }
        ImGui.SameLine();
        if (ImGui.Button("恢复默认", new Vector2(80 * U, 24 * U)))
        {
            _config.AvatarPath = "";
            _avatarInput = "";
        }
        if (!string.IsNullOrEmpty(_avatarInput) && !File.Exists(_avatarInput))
            ImGui.TextColored(BadRed, "路径不存在，请重新选择");

        // 预览
        var wrap = ResolveAvatar().GetWrapOrDefault();
        if (wrap != null && wrap.Width > 0)
        {
            float s = 48 * U;
            AvatarUtil.DrawCircle(ImGui.GetWindowDrawList(), wrap, ImGui.GetCursorScreenPos(), s);
            ImGui.Dummy(new Vector2(s, s));
        }
        ImGui.SameLine();
        ImGui.TextColored(SubText, "预览（悬浮球与主面板横幅共用）");
        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Spacing();

        ImGui.TextColored(TextColor, "分辨率适配");
        bool autoUi = _config.AutoUiScale;
        if (ImGui.Checkbox("自动适配分辨率（按屏幕高度缩放整体布局）", ref autoUi))
            _config.AutoUiScale = autoUi;
        ImGui.BeginDisabled(autoUi);
        float uiScale = _config.UiScale;
        ImGui.TextColored(TextColor, "手动整体缩放:");
        ImGui.SameLine();
        ImGui.PushItemWidth(200 * U);
        if (ImGui.SliderFloat("##UiScale", ref uiScale, 0.75f, 2.0f, "%.2f"))
            _config.UiScale = uiScale;
        ImGui.PopItemWidth();
        ImGui.EndDisabled();

        bool autoFont = _config.AutoFontScale;
        if (ImGui.Checkbox("字体随分辨率自动调整", ref autoFont))
            _config.AutoFontScale = autoFont;
        float fontScale = _config.FontScale;
        ImGui.TextColored(TextColor, "基础字号:");
        ImGui.SameLine();
        ImGui.PushItemWidth(200 * U);
        if (ImGui.SliderFloat("##FontScale", ref fontScale, 0.8f, 1.6f, "%.2f"))
            _config.FontScale = fontScale;
        ImGui.PopItemWidth();

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Spacing();
        ImGui.TextColored(SubText, "配色预览:");
        ImGui.TextColored(TextColor, "正文 123,456 G");
        ImGui.TextColored(SubText, "次级文字");
        ImGui.TextColored(Sakura, "标题/强调色");
        ImGui.TextColored(GoodGreen, "盈利色");
        ImGui.TextColored(BadRed, "亏损色");
        ImGui.TextColored(Sky, "信息色");
    }

    /// <summary>头像持久化：复制到插件配置目录（跨版本保留），AvatarPath 存持久路径；复制失败回退源路径</summary>
    private void PersistAvatar(string sourcePath)
    {
        if (string.IsNullOrEmpty(sourcePath) || !File.Exists(sourcePath)) return;
        try
        {
            var dir = _plugin.ConfigDirectory;
            Directory.CreateDirectory(dir);
            var ext = Path.GetExtension(sourcePath).ToLowerInvariant();
            if (ext is not (".png" or ".jpg" or ".jpeg" or ".webp")) ext = ".png";
            var dest = Path.Combine(dir, "avatar" + ext);
            var fullSrc = Path.GetFullPath(sourcePath);
            var fullDst = Path.GetFullPath(dest);
            if (!string.Equals(fullSrc, fullDst, StringComparison.OrdinalIgnoreCase))
                File.Copy(sourcePath, dest, true);
            _avatarInput = dest;
            _config.AvatarPath = dest;
        }
        catch
        {
            // 复制失败回退源路径，至少本次可用
            _avatarInput = sourcePath;
            _config.AvatarPath = sourcePath;
        }
    }

    private static readonly string[] TierKeys = { "G8", "G10", "G12", "G14", "G15", "G17", "G18", "绿图", "未分组" };

    private string TierOf(string name) =>
        _config.ItemTiers.TryGetValue(name, out var t) ? t : "未分组";

    /// <summary>分级文字颜色当前值（用户覆盖优先，否则主题色）</summary>
    private Vector4 LevelColor(string key)
    {
        if (_config.TextColors.TryGetValue(key, out var a) && a != null && a.Length == 4)
            return new Vector4(a[0], a[1], a[2], a[3]);
        var p = ThemePalette.Get(_config.Theme);
        return key switch
        {
            "accent" => p.Accent,
            "text" => p.Text,
            "sub" => p.Sub,
            "good" => p.Good,
            "bad" => p.Bad,
            "info" => p.Info,
            "warn" => p.Warn,
            "banner" => p.BannerText,
            _ => p.Text,
        };
    }

    private void DrawItemPriceSettings()
    {
        ImGui.TextColored(TextColor, "物品价格管理（按地图版本分组·可折叠）");
        ImGui.Spacing();

        bool autoPrice = _config.AutoPriceEnabled;
        if (ImGui.Checkbox("启用 Universalis 自动估值（锁定项除外）", ref autoPrice))
        {
            _config.AutoPriceEnabled = autoPrice;
            if (autoPrice) _ = _prices.RefreshAsync(_config.ItemPrices.Keys.Concat(new[] { "水晶晶簇" }));
        }
        ImGui.TextColored(TextColor, "服务器:");
        ImGui.SameLine();
        string world = _config.UniversalisWorld;
        if (UiUtil.InputText("##UniWorld", ref world, 32, 100 * U, U)) _config.UniversalisWorld = world;
        ImGui.SameLine();
        if (ImGui.Button("刷新市价", new Vector2(80 * U, 24 * U)))
            _ = _prices.RefreshAsync(_config.ItemPrices.Keys.Concat(new[] { "水晶晶簇" }));
        ImGui.TextColored(SubText, _prices.Busy
            ? "刷新中…"
            : _prices.Status + (_prices.LastUpdate != default ? $"　{_prices.LastUpdate:HH:mm:ss}" : ""));
        ImGui.Spacing();

        ImGui.BeginChild("ItemList", new Vector2(0, 260 * U), true, ImGuiWindowFlags.HorizontalScrollbar);
        if (_config.ItemPrices.Count == 0)
            ImGui.TextColored(SubText, "暂无配置物品，请在下方添加");

        var toRemove = new List<string>();
        foreach (var tier in TierKeys)
        {
            var names = _config.ItemPrices.Keys.Where(k => TierOf(k) == tier).ToList();
            if (names.Count == 0) continue;
            if (ImGui.CollapsingHeader($"{tier}（{names.Count}）", ImGuiTreeNodeFlags.DefaultOpen))
            {
                ImGui.Indent(8 * U);
                foreach (var name in names)
                {
                    // 第一行：物品名 + 市价（按内容宽度自动间距）
                    ImGui.TextColored(TextColor, name);
                    float x1 = ImGui.CalcTextSize(name).X + 16 * U;
                    ImGui.SameLine(x1);
                    ImGui.TextColored(SubText, "市价:");
                    ImGui.SameLine(x1 + ImGui.CalcTextSize("市价:").X + 6 * U);
                    ImGui.TextColored(TextColor, _prices.TryGetPrice(name, out var wan) ? $"{wan:N1}万" : "—");

                    // 第二行：手动单价 / 加工资 / 锁定 / 版本 / 删除（等比自动间距）
                    ImGui.Indent(16 * U);
                    ImGui.TextColored(SubText, "手动");
                    ImGui.SameLine(0, 6 * U);
                    double manual = _config.ItemPrices[name];
                    if (UiUtil.InputDouble($"##m_{name}", ref manual, "%.0f", 80 * U, U, 10, 100))
                        _config.ItemPrices[name] = Math.Max(0, manual);
                    ImGui.SameLine(0, 18 * U);
                    ImGui.TextColored(SubText, "加工资");
                    ImGui.SameLine(0, 6 * U);
                    double bonus = _config.ItemBonusWage.TryGetValue(name, out var b) ? b : 0;
                    if (UiUtil.InputDouble($"##b_{name}", ref bonus, "%.0f", 70 * U, U, 1, 10))
                        _config.ItemBonusWage[name] = Math.Max(0, bonus);
                    ImGui.SameLine(0, 18 * U);
                    bool locked = _config.PriceLocked.TryGetValue(name, out var lk) && lk;
                    if (ImGui.Checkbox($"锁##{name}", ref locked))
                        _config.PriceLocked[name] = locked;
                    if (ImGui.IsItemHovered()) ImGui.SetTooltip("锁定后忽略自动估价，只用手动单价");
                    ImGui.SameLine(0, 18 * U);
                    bool spec = _config.IsSpecial(name);
                    if (ImGui.Checkbox($"特##{name}", ref spec))
                        _config.ItemSpecial[name] = spec;
                    if (ImGui.IsItemHovered()) ImGui.SetTooltip("勾选后计入主界面特殊掉落物与报表过滤");
                    ImGui.SameLine(0, 18 * U);
                    int ti = Array.IndexOf(TierKeys, TierOf(name));
                    ImGui.PushItemWidth(70 * U);
                    if (ImGui.Combo($"##t_{name}", ref ti, TierKeys, TierKeys.Length))
                        _config.ItemTiers[name] = TierKeys[Math.Clamp(ti, 0, TierKeys.Length - 1)];
                    ImGui.PopItemWidth();
                    ImGui.SameLine(0, 18 * U);
                    if (ImGui.SmallButton($"删##{name}")) toRemove.Add(name);
                    ImGui.Unindent(16 * U);
                    ImGui.Spacing();
                }
                ImGui.Unindent(8 * U);
            }
        }
        foreach (var name in toRemove)
        {
            _config.ItemPrices.Remove(name);
            _config.ItemBonusWage.Remove(name);
            _config.ItemTiers.Remove(name);
            _config.PriceLocked.Remove(name);
        }
        // 横向滚动内容宽度
        ImGui.Dummy(new Vector2(760 * U, 1));
        ImGui.EndChild();

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Spacing();
        ImGui.TextColored(TextColor, "添加新物品");
        ImGui.Spacing();

        ImGui.TextColored(TextColor, "物品名称:");
        ImGui.SameLine();
        UiUtil.InputText("##NewItemName", ref _newItemName, 30, 160 * U, U);
        ImGui.SameLine();
        int nti = Array.IndexOf(TierKeys, _newItemTier);
        ImGui.PushItemWidth(80 * U);
        if (ImGui.Combo("##NewItemTier", ref nti, TierKeys, TierKeys.Length))
            _newItemTier = TierKeys[Math.Clamp(nti, 0, TierKeys.Length - 1)];
        ImGui.PopItemWidth();

        ImGui.TextColored(TextColor, "手动单价（万G）:");
        ImGui.SameLine();
        UiUtil.InputDouble("##NewItemPrice", ref _newItemPrice, "%.0f", 90 * U, U, 10, 100);

        ImGui.TextColored(TextColor, "加工资（万G/次）:");
        ImGui.SameLine();
        UiUtil.InputDouble("##NewItemBonus", ref _newItemBonus, "%.0f", 80 * U, U, 1, 10);

        ImGui.Spacing();
        if (ImGui.Button("添加物品", new Vector2(110 * U, 26 * U)))
        {
            if (!string.IsNullOrWhiteSpace(_newItemName))
            {
                var n = _newItemName.Trim();
                _config.ItemPrices[n] = _newItemPrice;
                _config.ItemBonusWage[n] = _newItemBonus;
                _config.ItemTiers[n] = _newItemTier;
                _newItemName = "";
                _newItemPrice = 0;
                _newItemBonus = 0;
            }
        }
    }

    private string _newItemName = "";
    private double _newItemPrice;
    private double _newItemBonus;
    private string _newItemTier = "G18";

    // 工资反推计算器输入（跨帧持久，避免每帧重置导致无法输入）
    private int _calcTotalMaps = 50;
    private double _calcTotalWage = 200;
    private string _wageItemName = "";
    private double _wageItemBonus;

    private void DrawWageSettings()
    {
        ImGui.TextColored(TextColor, "工资设置");
        ImGui.TextColored(SubText, "工资支出按交易付钱记录自动统计，下方参数仅用于计算器预览");
        ImGui.Spacing();

        int workers = _config.WorkerCount;
        ImGui.TextColored(TextColor, "打工仔人数（不含老板）:");
        ImGui.SameLine();
        if (UiUtil.InputInt("##WorkerCount", ref workers, 60 * U, U, 1, 1))
            _config.WorkerCount = Math.Clamp(workers, 1, 63);

        double wage = _config.WagePerMapPerPerson;
        ImGui.TextColored(TextColor, "每人每图工资（万G）:");
        ImGui.SameLine();
        if (UiUtil.InputDouble("##WagePerMap", ref wage, "%.2f", 90 * U, U, 0.5, 1))
            _config.WagePerMapPerPerson = Math.Max(0, wage);

        double additional = _config.AdditionalCost;
        ImGui.TextColored(TextColor, "附加成本（万G）:");
        ImGui.SameLine();
        if (UiUtil.InputDouble("##AdditionalCost", ref additional, "%.1f", 90 * U, U, 1, 10))
            _config.AdditionalCost = Math.Max(0, additional);

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Spacing();
        ImGui.TextColored(TextColor, "工资计算器");
        ImGui.TextColored(SubText, "由「一车总图 + 每人总工资」反推每人每图工资:");

        ImGui.TextColored(TextColor, "一车总图:");
        ImGui.SameLine();
        if (UiUtil.InputInt("##CalcTotalMaps", ref _calcTotalMaps, 60 * U, U))
            _calcTotalMaps = Math.Max(0, _calcTotalMaps);
        ImGui.TextColored(TextColor, "每人总工资（万G）:");
        ImGui.SameLine();
        if (UiUtil.InputDouble("##CalcTotalWage", ref _calcTotalWage, "%.0f", 90 * U, U, 10, 50))
            _calcTotalWage = Math.Max(0, _calcTotalWage);
        if (_calcTotalMaps > 0)
        {
            double perMap = _calcTotalWage / _calcTotalMaps;
            ImGui.TextColored(Mint, $"→ 每人每图: {perMap:F1} 万G");
            ImGui.SameLine();
            if (ImGui.SmallButton("应用"))
                _config.WagePerMapPerPerson = perMap;
        }

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Spacing();
        ImGui.TextColored(TextColor, "特殊物品奖励工资");
        ImGui.TextColored(SubText, "掉落检测命中时按次数给打工仔加奖励");
        ImGui.Spacing();

        var bonusList = _config.ItemBonusWage.Where(kv => kv.Value > 0).ToList();
        if (bonusList.Count == 0)
            ImGui.TextColored(SubText, "暂无特殊物品（可在下方添加）");
        foreach (var kv in bonusList)
        {
            ImGui.TextColored(TextColor, kv.Key);
            ImGui.SameLine(220 * U);
            ImGui.TextColored(SubText, "奖励(万G/次):");
            ImGui.SameLine();
            double b = kv.Value;
            if (UiUtil.InputDouble($"##wagebonus_{kv.Key}", ref b, "%.0f", 70 * U, U, 1, 10))
                _config.ItemBonusWage[kv.Key] = Math.Max(0, b);
            ImGui.SameLine();
            if (ImGui.SmallButton($"删##wagebonus_{kv.Key}"))
                _config.ItemBonusWage.Remove(kv.Key);
        }

        ImGui.Spacing();
        ImGui.TextColored(TextColor, "添加特殊物品:");
        ImGui.SameLine();
        UiUtil.InputText("##wageItemName", ref _wageItemName, 30, 140 * U, U);
        ImGui.SameLine();
        ImGui.TextColored(SubText, "奖励(万G/次):");
        ImGui.SameLine();
        UiUtil.InputDouble("##wageItemBonus", ref _wageItemBonus, "%.0f", 70 * U, U, 1, 10);
        ImGui.SameLine();
        if (ImGui.SmallButton("添加"))
        {
            if (!string.IsNullOrWhiteSpace(_wageItemName))
            {
                var n = _wageItemName.Trim();
                _config.ItemBonusWage[n] = Math.Max(0, _wageItemBonus);
                if (!_config.ItemPrices.ContainsKey(n)) _config.ItemPrices[n] = 0; // 确保进入掉落检测白名单
                _wageItemName = "";
                _wageItemBonus = 0;
            }
        }

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Spacing();
        ImGui.TextColored(TextColor, "当前段预览（仅供参考）");
        double previewWage = _config.WorkerCount * _config.WagePerMapPerPerson * _plugin.DataMapNum * 10000;
        ImGui.TextColored(SubText, $"地图 {_plugin.DataMapNum} 张 → 推算工资 {previewWage:N0} G");
        ImGui.TextColored(BadRed, "⚠ 实际盈亏以交易付钱记录为准，此处推算不计入成本");
        ImGui.TextColored(SubText, "买图/传送消耗按实际记录计入（总览页支出记录）");
    }

    private void DrawQuerySettings()
    {
        ImGui.TextColored(TextColor, "挖宝查询输出项");
        ImGui.TextColored(SubText, "勾选需要在小队/默语报表中输出的项目");
        ImGui.Spacing();

        bool v;
        v = _config.ReportIncludeStats;
        if (ImGui.Checkbox("基础统计（图数/绿图/洞数/底数）", ref v)) _config.ReportIncludeStats = v;

        v = _config.ReportIncludeLayers;
        if (ImGui.Checkbox("层数（每张图最终层数连写）", ref v)) _config.ReportIncludeLayers = v;

        v = _config.ReportIncludeTemple;
        if (ImGui.Checkbox("神殿层数", ref v)) _config.ReportIncludeTemple = v;

        v = _config.ReportIncludeCanal;
        if (ImGui.Checkbox("运河/选门路线", ref v)) _config.ReportIncludeCanal = v;

        v = _config.ReportIncludeLoot;
        if (ImGui.Checkbox("掉落内容", ref v)) _config.ReportIncludeLoot = v;

        v = _config.ReportIncludeProfit;
        if (ImGui.Checkbox("金币与盈亏", ref v)) _config.ReportIncludeProfit = v;

        v = _config.ReportOnlySpecial;
        if (ImGui.Checkbox("掉落只输出特殊掉落物", ref v)) _config.ReportOnlySpecial = v;
    }

    private void DrawModuleToggles()
    {
        ImGui.TextColored(TextColor, "功能模块");
        ImGui.Spacing();

        bool v;

        bool sync = _config.SyncAllAccounts;
        if (ImGui.Checkbox("全账号同步相同设置（悬浮球位置/窗口/其他设置）", ref sync)) _config.SyncAllAccounts = sync;
        ImGui.TextColored(SubText, "关闭=按账号识别码区分；开启=所有账号共用一份设置（保存后生效）");

        v = _config.EnableAutoDetect;
        if (ImGui.Checkbox("基础功能：自动检测日志", ref v)) _config.EnableAutoDetect = v;

        v = _config.AutoResetOnParty;
        if (ImGui.Checkbox("重置类：进招募/自开招募/加小队自动重置", ref v)) _config.AutoResetOnParty = v;
        ImGui.TextColored(SubText, "　　同一队长不重复重置");

        bool ps = _config.PersistSession;
        if (ImGui.Checkbox("掉线保护（本地会话存档，重启/掉线不丢数据）", ref ps)) _config.PersistSession = ps;

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Spacing();
        ImGui.TextColored(SubText, "提示：修改立即生效，但需点击「保存设置」才会持久化。");
        ImGui.TextColored(SubText, "标记/青魔/CSV表格功能不在本插件范围内。");

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Spacing();
        ImGui.TextColored(TextColor, "悬浮球大小");
        int ballSize = _config.FloatBallSize;
        ImGui.PushItemWidth(200 * U);
        if (ImGui.SliderInt("##BallSize", ref ballSize, 48, 160, "%d px"))
            _config.FloatBallSize = ballSize;
        ImGui.PopItemWidth();
        ImGui.TextColored(SubText, "也可以悬停悬浮球滚轮调整");

        ImGui.Spacing();
        if (UiUtil.Button("重看新手引导", U))
            _plugin.RestartGuide();
    }

    private void DrawMessageSettings()
    {
        ImGui.TextColored(TextColor, "发送后端");
        string[] backends = { "鲶鱼精邮差", "内置原生(实验)", "仅剪贴板" };
        int sb = Math.Clamp(_config.SendBackend, 0, 2);
        ImGui.PushItemWidth(160 * U);
        if (ImGui.Combo("发送后端##backend", ref sb, backends, backends.Length)) _config.SendBackend = sb;
        ImGui.PopItemWidth();
        ImGui.TextColored(SubText, "内置原生=游戏Shell命令直发小队，不装邮差也能自动输出；异常自动回退剪贴板");
        ImGui.Spacing();

        ImGui.TextColored(TextColor, "发送方式（鲶鱼精邮差）");
        string[] modes = { "自动（IPC优先→HTTP→剪贴板）", "仅 IPC", "仅 HTTP", "仅剪贴板" };
        int mode = Math.Clamp(_config.SendMode, 0, 3);
        ImGui.PushItemWidth(260 * U);
        if (ImGui.Combo("##SendMode", ref mode, modes, modes.Length)) _config.SendMode = mode;
        ImGui.PopItemWidth();

        ImGui.TextColored(TextColor, "邮差 HTTP 端口:");
        ImGui.SameLine();
        int port = _config.PostNamazuPort;
        if (UiUtil.InputInt("##Port", ref port, 80 * U, U)) _config.PostNamazuPort = Math.Clamp(port, 1, 65535);

        if (ImGui.Button("测试连接", new Vector2(100 * U, 26 * U))) _plugin.TestPostNamazu();
        ImGui.SameLine();
        if (ImGui.Button("重新探测IPC", new Vector2(110 * U, 26 * U))) _plugin.RefreshBridge();
        ImGui.TextColored(SubText, $"状态: {_plugin.BridgeStatus}");
        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Spacing();

        ImGui.TextColored(TextColor, "提醒与频道（0默语 1小队）");
        string[] chans = { "默语", "小队" };
        bool v;
        v = _config.RollReminder;
        if (ImGui.Checkbox("roll点提醒", ref v)) _config.RollReminder = v;
        int rc = _config.RollChannel;
        ImGui.PushItemWidth(90 * U);
        if (ImGui.Combo("频道##roll", ref rc, chans, chans.Length)) _config.RollChannel = rc;
        ImGui.PopItemWidth();
        string rt = _config.RollText;
        if (UiUtil.InputText("语句##roll", ref rt, 120, 200 * U, U)) _config.RollText = rt;
        ImGui.Spacing();

        v = _config.DoorGlowNotice;
        if (ImGui.Checkbox("门发光提醒", ref v)) _config.DoorGlowNotice = v;
        int dc = _config.DoorGlowChannel;
        ImGui.PushItemWidth(90 * U);
        if (ImGui.Combo("频道##glow", ref dc, chans, chans.Length)) _config.DoorGlowChannel = dc;
        ImGui.PopItemWidth();
        string dt = _config.DoorGlowText;
        if (UiUtil.InputText("语句##glow({door})", ref dt, 120, 200 * U, U)) _config.DoorGlowText = dt;
        ImGui.Spacing();

        v = _config.DutyEndEcho;
        if (ImGui.Checkbox("出洞计图提醒", ref v)) _config.DutyEndEcho = v;
        int ec = _config.DutyEndChannel;
        ImGui.PushItemWidth(90 * U);
        if (ImGui.Combo("频道##end", ref ec, chans, chans.Length)) _config.DutyEndChannel = ec;
        ImGui.PopItemWidth();
        string et = _config.DutyEndText;
        if (UiUtil.InputText("语句##end({maps}{green}{portals}{bottoms})", ref et, 160, 220 * U, U)) _config.DutyEndText = et;
        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Spacing();

        ImGui.TextColored(TextColor, "选门骰子");
        bool ds = _config.DiceSendParty;
        if (ImGui.Checkbox("掷骰结果发送至小队", ref ds)) _config.DiceSendParty = ds;
        string dp = _config.DicePartyText;
        if (UiUtil.InputText("小队语句##dice({choices}{result})", ref dp, 120, 220 * U, U)) _config.DicePartyText = dp;
        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Spacing();

        ImGui.TextColored(TextColor, "实时预测（转盘召唤/开门结果）");
        bool fd = _config.ForecastDisplayEnabled;
        if (ImGui.Checkbox("聊天显示", ref fd)) _config.ForecastDisplayEnabled = fd;
        string[] fchans = { "默语", "小队" };
        int fc = Math.Clamp(_config.ForecastChannel, 0, 1);
        ImGui.PushItemWidth(90 * U);
        if (ImGui.Combo("频道##forecast", ref fc, fchans, fchans.Length)) _config.ForecastChannel = fc;
        ImGui.PopItemWidth();
        ImGui.TextColored(SubText, "关闭后仍预测并写入逐层记录，但不发送到任何频道");
        ImGui.Spacing();

        ImGui.TextColored(TextColor, "观测站选门建议");
        bool de = _config.DoorAdviceEnabled;
        if (ImGui.Checkbox("启用选门建议", ref de)) _config.DoorAdviceEnabled = de;
        string[] dchans = { "默语", "小队" };
        int dac = Math.Clamp(_config.DoorAdviceChannel, 0, 1);
        ImGui.PushItemWidth(90 * U);
        if (ImGui.Combo("频道##dooradvice", ref dac, dchans, dchans.Length)) _config.DoorAdviceChannel = dac;
        ImGui.PopItemWidth();
        ImGui.TextColored(SubText, "选择小队时，若当前为单人挖宝状态会自动改发默语");
    }

    public void Dispose() { }
}
