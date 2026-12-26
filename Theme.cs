using System.Numerics;

namespace TreasureHunter;

/// <summary>
/// 主题调色板 - 玻璃水晶 / 经典纯色(黑 白 青 蓝 粉)
/// 每个主题统一分配背景、卡片、边框、正文、次级文字、强调色与控件色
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

    public static ThemePalette Get(int theme)
    {
        return theme switch
        {
            1 => Black(),
            2 => White(),
            3 => Cyan(),
            4 => Blue(),
            5 => Pink(),
            _ => Glass(),
        };
    }

    /// <summary>玻璃水晶：半透明底 + 冰晶青强调</summary>
    private static ThemePalette Glass() => new()
    {
        WindowBg = new(0.10f, 0.14f, 0.20f, 0.60f),
        CardBg = new(0.16f, 0.22f, 0.30f, 0.45f),
        CardBorder = new(0.60f, 0.85f, 1.00f, 0.35f),
        Accent = new(0.55f, 0.90f, 1.00f, 1f),
        Accent2 = new(0.80f, 0.95f, 1.00f, 1f),
        Good = new(0.55f, 0.95f, 0.80f, 1f),
        Warn = new(0.95f, 0.90f, 0.70f, 1f),
        Info = new(0.60f, 0.85f, 1.00f, 1f),
        Bad = new(1.00f, 0.55f, 0.60f, 1f),
        Text = new(0.92f, 0.97f, 1.00f, 1f),
        Sub = new(0.65f, 0.75f, 0.85f, 1f),
        BannerText = new(0.05f, 0.15f, 0.25f, 1f),
        Button = new(0.20f, 0.30f, 0.40f, 0.85f),
        ButtonHover = new(0.28f, 0.40f, 0.52f, 0.90f),
        ButtonActive = new(0.16f, 0.24f, 0.32f, 0.90f),
        FrameBg = new(0.18f, 0.26f, 0.34f, 0.80f),
        FrameHover = new(0.24f, 0.33f, 0.42f, 0.85f),
        TitleBg = new(0.12f, 0.20f, 0.28f, 0.85f),
        Tab = new(0.16f, 0.24f, 0.32f, 0.80f),
        TabHover = new(0.30f, 0.45f, 0.58f, 0.90f),
        TabActive = new(0.35f, 0.55f, 0.70f, 0.95f),
        Header = new(0.20f, 0.30f, 0.40f, 0.85f),
        HeaderHover = new(0.28f, 0.40f, 0.52f, 0.90f),
        HeaderActive = new(0.30f, 0.45f, 0.58f, 0.90f),
        BannerA = new(0.55f, 0.90f, 1.00f, 0.85f),
        BannerB = new(0.85f, 0.97f, 1.00f, 0.85f),
    };

    /// <summary>经典·黑</summary>
    private static ThemePalette Black() => new()
    {
        WindowBg = new(0.08f, 0.08f, 0.09f, 0.97f),
        CardBg = new(0.14f, 0.14f, 0.16f, 0.95f),
        CardBorder = new(0.35f, 0.35f, 0.38f, 0.60f),
        Accent = new(0.85f, 0.85f, 0.88f, 1f),
        Accent2 = new(0.65f, 0.65f, 0.70f, 1f),
        Good = new(0.55f, 0.90f, 0.60f, 1f),
        Warn = new(0.90f, 0.85f, 0.60f, 1f),
        Info = new(0.60f, 0.80f, 0.90f, 1f),
        Bad = new(0.95f, 0.50f, 0.50f, 1f),
        Text = new(0.92f, 0.92f, 0.92f, 1f),
        Sub = new(0.62f, 0.62f, 0.65f, 1f),
        BannerText = new(0.92f, 0.92f, 0.95f, 1f),
        Button = new(0.22f, 0.22f, 0.24f, 1f),
        ButtonHover = new(0.30f, 0.30f, 0.33f, 1f),
        ButtonActive = new(0.18f, 0.18f, 0.20f, 1f),
        FrameBg = new(0.18f, 0.18f, 0.20f, 1f),
        FrameHover = new(0.24f, 0.24f, 0.27f, 1f),
        TitleBg = new(0.12f, 0.12f, 0.14f, 1f),
        Tab = new(0.16f, 0.16f, 0.18f, 1f),
        TabHover = new(0.30f, 0.30f, 0.33f, 1f),
        TabActive = new(0.38f, 0.38f, 0.42f, 1f),
        Header = new(0.22f, 0.22f, 0.24f, 1f),
        HeaderHover = new(0.30f, 0.30f, 0.33f, 1f),
        HeaderActive = new(0.34f, 0.34f, 0.38f, 1f),
        BannerA = new(0.30f, 0.30f, 0.32f, 1f),
        BannerB = new(0.18f, 0.18f, 0.20f, 1f),
    };

    /// <summary>经典·白</summary>
    private static ThemePalette White() => new()
    {
        WindowBg = new(0.94f, 0.94f, 0.96f, 0.97f),
        CardBg = new(1.00f, 1.00f, 1.00f, 0.92f),
        CardBorder = new(0.70f, 0.70f, 0.76f, 0.60f),
        Accent = new(0.25f, 0.25f, 0.30f, 1f),
        Accent2 = new(0.45f, 0.45f, 0.52f, 1f),
        Good = new(0.15f, 0.60f, 0.30f, 1f),
        Warn = new(0.75f, 0.50f, 0.10f, 1f),
        Info = new(0.15f, 0.45f, 0.70f, 1f),
        Bad = new(0.80f, 0.20f, 0.25f, 1f),
        Text = new(0.15f, 0.15f, 0.18f, 1f),
        Sub = new(0.45f, 0.45f, 0.50f, 1f),
        BannerText = new(0.15f, 0.15f, 0.18f, 1f),
        Button = new(0.85f, 0.85f, 0.88f, 1f),
        ButtonHover = new(0.78f, 0.78f, 0.82f, 1f),
        ButtonActive = new(0.72f, 0.72f, 0.76f, 1f),
        FrameBg = new(0.88f, 0.88f, 0.91f, 1f),
        FrameHover = new(0.82f, 0.82f, 0.86f, 1f),
        TitleBg = new(0.82f, 0.82f, 0.86f, 1f),
        Tab = new(0.86f, 0.86f, 0.90f, 1f),
        TabHover = new(0.75f, 0.75f, 0.82f, 1f),
        TabActive = new(0.68f, 0.68f, 0.76f, 1f),
        Header = new(0.85f, 0.85f, 0.88f, 1f),
        HeaderHover = new(0.78f, 0.78f, 0.82f, 1f),
        HeaderActive = new(0.72f, 0.72f, 0.76f, 1f),
        BannerA = new(0.88f, 0.88f, 0.92f, 1f),
        BannerB = new(0.78f, 0.78f, 0.84f, 1f),
    };

    /// <summary>经典·青</summary>
    private static ThemePalette Cyan() => new()
    {
        WindowBg = new(0.05f, 0.15f, 0.17f, 0.97f),
        CardBg = new(0.08f, 0.22f, 0.25f, 0.95f),
        CardBorder = new(0.30f, 0.70f, 0.75f, 0.50f),
        Accent = new(0.40f, 0.90f, 0.95f, 1f),
        Accent2 = new(0.60f, 0.85f, 0.88f, 1f),
        Good = new(0.50f, 0.95f, 0.70f, 1f),
        Warn = new(0.95f, 0.90f, 0.60f, 1f),
        Info = new(0.50f, 0.85f, 0.95f, 1f),
        Bad = new(1.00f, 0.55f, 0.55f, 1f),
        Text = new(0.85f, 0.97f, 0.98f, 1f),
        Sub = new(0.55f, 0.75f, 0.78f, 1f),
        BannerText = new(0.90f, 1.00f, 1.00f, 1f),
        Button = new(0.10f, 0.30f, 0.33f, 1f),
        ButtonHover = new(0.15f, 0.40f, 0.44f, 1f),
        ButtonActive = new(0.08f, 0.25f, 0.28f, 1f),
        FrameBg = new(0.10f, 0.28f, 0.31f, 1f),
        FrameHover = new(0.14f, 0.35f, 0.38f, 1f),
        TitleBg = new(0.07f, 0.20f, 0.22f, 1f),
        Tab = new(0.08f, 0.25f, 0.28f, 1f),
        TabHover = new(0.15f, 0.42f, 0.46f, 1f),
        TabActive = new(0.20f, 0.52f, 0.56f, 1f),
        Header = new(0.10f, 0.30f, 0.33f, 1f),
        HeaderHover = new(0.15f, 0.40f, 0.44f, 1f),
        HeaderActive = new(0.18f, 0.46f, 0.50f, 1f),
        BannerA = new(0.20f, 0.70f, 0.75f, 1f),
        BannerB = new(0.10f, 0.40f, 0.45f, 1f),
    };

    /// <summary>经典·蓝</summary>
    private static ThemePalette Blue() => new()
    {
        WindowBg = new(0.06f, 0.10f, 0.20f, 0.97f),
        CardBg = new(0.10f, 0.16f, 0.30f, 0.95f),
        CardBorder = new(0.35f, 0.50f, 0.85f, 0.50f),
        Accent = new(0.50f, 0.70f, 1.00f, 1f),
        Accent2 = new(0.65f, 0.78f, 0.95f, 1f),
        Good = new(0.50f, 0.90f, 0.65f, 1f),
        Warn = new(0.95f, 0.88f, 0.60f, 1f),
        Info = new(0.55f, 0.80f, 1.00f, 1f),
        Bad = new(1.00f, 0.55f, 0.60f, 1f),
        Text = new(0.88f, 0.93f, 1.00f, 1f),
        Sub = new(0.60f, 0.68f, 0.85f, 1f),
        BannerText = new(0.92f, 0.96f, 1.00f, 1f),
        Button = new(0.14f, 0.22f, 0.42f, 1f),
        ButtonHover = new(0.20f, 0.30f, 0.55f, 1f),
        ButtonActive = new(0.11f, 0.18f, 0.35f, 1f),
        FrameBg = new(0.13f, 0.20f, 0.38f, 1f),
        FrameHover = new(0.17f, 0.26f, 0.47f, 1f),
        TitleBg = new(0.09f, 0.14f, 0.28f, 1f),
        Tab = new(0.11f, 0.17f, 0.33f, 1f),
        TabHover = new(0.22f, 0.32f, 0.60f, 1f),
        TabActive = new(0.28f, 0.40f, 0.72f, 1f),
        Header = new(0.14f, 0.22f, 0.42f, 1f),
        HeaderHover = new(0.20f, 0.30f, 0.55f, 1f),
        HeaderActive = new(0.24f, 0.35f, 0.64f, 1f),
        BannerA = new(0.25f, 0.45f, 0.90f, 1f),
        BannerB = new(0.12f, 0.25f, 0.60f, 1f),
    };

    /// <summary>经典·粉</summary>
    private static ThemePalette Pink() => new()
    {
        WindowBg = new(0.20f, 0.10f, 0.15f, 0.97f),
        CardBg = new(0.28f, 0.15f, 0.22f, 0.95f),
        CardBorder = new(0.90f, 0.50f, 0.65f, 0.50f),
        Accent = new(1.00f, 0.60f, 0.75f, 1f),
        Accent2 = new(0.90f, 0.70f, 0.80f, 1f),
        Good = new(0.60f, 0.95f, 0.70f, 1f),
        Warn = new(1.00f, 0.88f, 0.65f, 1f),
        Info = new(0.70f, 0.85f, 1.00f, 1f),
        Bad = new(1.00f, 0.45f, 0.50f, 1f),
        Text = new(1.00f, 0.92f, 0.95f, 1f),
        Sub = new(0.80f, 0.60f, 0.70f, 1f),
        BannerText = new(0.30f, 0.10f, 0.20f, 1f),
        Button = new(0.40f, 0.20f, 0.30f, 1f),
        ButtonHover = new(0.52f, 0.28f, 0.40f, 1f),
        ButtonActive = new(0.34f, 0.16f, 0.25f, 1f),
        FrameBg = new(0.36f, 0.19f, 0.28f, 1f),
        FrameHover = new(0.45f, 0.25f, 0.35f, 1f),
        TitleBg = new(0.28f, 0.14f, 0.21f, 1f),
        Tab = new(0.32f, 0.17f, 0.25f, 1f),
        TabHover = new(0.55f, 0.30f, 0.42f, 1f),
        TabActive = new(0.68f, 0.38f, 0.52f, 1f),
        Header = new(0.40f, 0.20f, 0.30f, 1f),
        HeaderHover = new(0.52f, 0.28f, 0.40f, 1f),
        HeaderActive = new(0.60f, 0.33f, 0.46f, 1f),
        BannerA = new(1.00f, 0.60f, 0.75f, 1f),
        BannerB = new(0.80f, 0.40f, 0.60f, 1f),
    };
}