using System.Numerics;

namespace TreasureHunter;

/// <summary>
/// 主题调色板 - 明日方舟风格 / FF14 原生风格
/// 统一分配背景、卡片、边框、字色、控件色、圆角、字距与字体倍率
/// </summary>
public class ThemePalette
{
    public Vector4 WindowBg, CardBg, CardBorder;
    public Vector4 Accent, Accent2, Good, Warn, Info, Bad;
    public Vector4 Text, Sub, BannerText;
    public Vector4 Button, ButtonHover, ButtonActive;
    public Vector4 FrameBg, FrameHover, TitleBg;
    public Vector4 Tab, TabHover, TabActive;
    public Vector4 Header, HeaderHover, HeaderActive;
    public Vector4 BannerA, BannerB;

    /// <summary>横幅样式：0=渐变(FF14) 1=平直+强调条(明日方舟)</summary>
    public int BannerStyle;
    public float WindowRounding, FrameRounding, ChildRounding, TabRounding;
    public Vector2 Spacing;
    /// <summary>主题字体倍率</summary>
    public float FontMul;
    /// <summary>数字是否用等宽字体（工业感）</summary>
    public bool MonoNumbers;

    public static ThemePalette Get(int theme) => theme == 1 ? Ffxiv() : Arknights();

    /// <summary>明日方舟：炭黑工业风 + 警示黄强调 + 锐利直角 + 等宽数字</summary>
    private static ThemePalette Arknights() => new()
    {
        WindowBg = new(0.10f, 0.11f, 0.13f, 0.96f),
        CardBg = new(0.14f, 0.15f, 0.18f, 0.92f),
        CardBorder = new(0.35f, 0.37f, 0.40f, 0.50f),
        Accent = new(1.00f, 0.80f, 0.00f, 1f),
        Accent2 = new(0.60f, 0.85f, 0.95f, 1f),
        Good = new(0.55f, 0.85f, 0.45f, 1f),
        Warn = new(1.00f, 0.65f, 0.20f, 1f),
        Info = new(0.55f, 0.80f, 0.95f, 1f),
        Bad = new(0.95f, 0.35f, 0.30f, 1f),
        Text = new(0.93f, 0.94f, 0.96f, 1f),
        Sub = new(0.62f, 0.65f, 0.70f, 1f),
        BannerText = new(0.95f, 0.96f, 0.98f, 1f),
        Button = new(0.20f, 0.22f, 0.26f, 1f),
        ButtonHover = new(0.28f, 0.30f, 0.35f, 1f),
        ButtonActive = new(0.16f, 0.18f, 0.21f, 1f),
        FrameBg = new(0.17f, 0.19f, 0.22f, 1f),
        FrameHover = new(0.23f, 0.25f, 0.29f, 1f),
        TitleBg = new(0.12f, 0.13f, 0.15f, 1f),
        Tab = new(0.15f, 0.16f, 0.19f, 1f),
        TabHover = new(0.30f, 0.32f, 0.36f, 1f),
        TabActive = new(0.25f, 0.27f, 0.30f, 1f),
        Header = new(0.20f, 0.22f, 0.26f, 1f),
        HeaderHover = new(0.28f, 0.30f, 0.35f, 1f),
        HeaderActive = new(0.24f, 0.26f, 0.30f, 1f),
        BannerA = new(0.16f, 0.17f, 0.20f, 1f),
        BannerB = new(0.10f, 0.11f, 0.13f, 1f),
        BannerStyle = 1,
        WindowRounding = 2f,
        FrameRounding = 2f,
        ChildRounding = 2f,
        TabRounding = 0f,
        Spacing = new Vector2(6, 4),
        FontMul = 0.95f,
        MonoNumbers = true,
    };

    /// <summary>FF14 原生：深褐面板 + 金铜边框 + 羊皮纸字色 + 中等圆角</summary>
    private static ThemePalette Ffxiv() => new()
    {
        WindowBg = new(0.13f, 0.11f, 0.09f, 0.96f),
        CardBg = new(0.19f, 0.16f, 0.13f, 0.93f),
        CardBorder = new(0.78f, 0.68f, 0.45f, 0.55f),
        Accent = new(0.85f, 0.70f, 0.35f, 1f),
        Accent2 = new(0.75f, 0.65f, 0.45f, 1f),
        Good = new(0.55f, 0.75f, 0.35f, 1f),
        Warn = new(0.90f, 0.75f, 0.40f, 1f),
        Info = new(0.60f, 0.70f, 0.85f, 1f),
        Bad = new(0.80f, 0.30f, 0.25f, 1f),
        Text = new(0.92f, 0.87f, 0.75f, 1f),
        Sub = new(0.68f, 0.62f, 0.50f, 1f),
        BannerText = new(0.95f, 0.90f, 0.78f, 1f),
        Button = new(0.28f, 0.24f, 0.19f, 1f),
        ButtonHover = new(0.36f, 0.31f, 0.24f, 1f),
        ButtonActive = new(0.22f, 0.19f, 0.15f, 1f),
        FrameBg = new(0.24f, 0.21f, 0.17f, 1f),
        FrameHover = new(0.30f, 0.26f, 0.21f, 1f),
        TitleBg = new(0.17f, 0.14f, 0.11f, 1f),
        Tab = new(0.20f, 0.17f, 0.14f, 1f),
        TabHover = new(0.36f, 0.31f, 0.24f, 1f),
        TabActive = new(0.45f, 0.38f, 0.28f, 1f),
        Header = new(0.28f, 0.24f, 0.19f, 1f),
        HeaderHover = new(0.36f, 0.31f, 0.24f, 1f),
        HeaderActive = new(0.40f, 0.34f, 0.26f, 1f),
        BannerA = new(0.35f, 0.29f, 0.20f, 1f),
        BannerB = new(0.16f, 0.13f, 0.10f, 1f),
        BannerStyle = 0,
        WindowRounding = 6f,
        FrameRounding = 4f,
        ChildRounding = 4f,
        TabRounding = 4f,
        Spacing = new Vector2(8, 6),
        FontMul = 1.0f,
        MonoNumbers = false,
    };
}