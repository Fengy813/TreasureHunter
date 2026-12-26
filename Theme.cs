using System.Numerics;

namespace TreasureHunter;

/// <summary>
/// 主题调色板 - 原生 / 工业风 / 像素风 / 简约风
/// 主题只改变配色；圆角/字距/字体倍率等布局参数全主题统一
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

    // 布局参数：全主题统一（主题仅配色）
    public int BannerStyle = 0;
    public float WindowRounding = 6f, FrameRounding = 4f, ChildRounding = 4f, TabRounding = 4f;
    public Vector2 Spacing = new(8, 6);
    public float FontMul = 1f;
    public bool MonoNumbers = false;

    public static ThemePalette Get(int theme) => theme switch
    {
        1 => Industrial(),
        2 => Pixel(),
        3 => Minimal(),
        _ => Native(),
    };

    /// <summary>应用用户分级文字颜色覆盖</summary>
    public void ApplyOverrides(Dictionary<string, float[]> ov)
    {
        if (ov == null) return;
        if (Try("accent", out var c)) Accent = c;
        if (Try("text", out c)) Text = c;
        if (Try("sub", out c)) Sub = c;
        if (Try("good", out c)) Good = c;
        if (Try("bad", out c)) Bad = c;
        if (Try("info", out c)) Info = c;
        if (Try("warn", out c)) Warn = c;
        if (Try("banner", out c)) BannerText = c;

        bool Try(string k, out Vector4 v)
        {
            if (ov.TryGetValue(k, out var a) && a != null && a.Length == 4)
            {
                v = new Vector4(a[0], a[1], a[2], a[3]);
                return true;
            }
            v = default;
            return false;
        }
    }

    /// <summary>原生（FF14 深褐金铜 + 羊皮纸字色）</summary>
    private static ThemePalette Native() => new()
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
    };

    /// <summary>工业风（钢灰 + 安全橙）</summary>
    private static ThemePalette Industrial() => new()
    {
        WindowBg = new(0.13f, 0.14f, 0.15f, 0.96f),
        CardBg = new(0.18f, 0.19f, 0.21f, 0.93f),
        CardBorder = new(0.45f, 0.47f, 0.50f, 0.50f),
        Accent = new(1.00f, 0.55f, 0.10f, 1f),
        Accent2 = new(0.75f, 0.78f, 0.80f, 1f),
        Good = new(0.55f, 0.80f, 0.45f, 1f),
        Warn = new(1.00f, 0.80f, 0.20f, 1f),
        Info = new(0.55f, 0.70f, 0.85f, 1f),
        Bad = new(0.90f, 0.30f, 0.25f, 1f),
        Text = new(0.90f, 0.92f, 0.94f, 1f),
        Sub = new(0.60f, 0.63f, 0.66f, 1f),
        BannerText = new(0.95f, 0.96f, 0.97f, 1f),
        Button = new(0.25f, 0.26f, 0.28f, 1f),
        ButtonHover = new(0.33f, 0.34f, 0.37f, 1f),
        ButtonActive = new(0.20f, 0.21f, 0.23f, 1f),
        FrameBg = new(0.22f, 0.23f, 0.25f, 1f),
        FrameHover = new(0.28f, 0.29f, 0.32f, 1f),
        TitleBg = new(0.16f, 0.17f, 0.18f, 1f),
        Tab = new(0.19f, 0.20f, 0.22f, 1f),
        TabHover = new(0.33f, 0.34f, 0.37f, 1f),
        TabActive = new(0.42f, 0.43f, 0.46f, 1f),
        Header = new(0.25f, 0.26f, 0.28f, 1f),
        HeaderHover = new(0.33f, 0.34f, 0.37f, 1f),
        HeaderActive = new(0.38f, 0.39f, 0.42f, 1f),
        BannerA = new(0.25f, 0.26f, 0.28f, 1f),
        BannerB = new(0.15f, 0.16f, 0.17f, 1f),
    };

    /// <summary>像素风（复古深蓝 + 霓虹绿/品红）</summary>
    private static ThemePalette Pixel() => new()
    {
        // 观感适配：拉开窗/卡层次、边框降饱和防刺眼、次级字提亮保证对比
        WindowBg = new(0.06f, 0.07f, 0.13f, 0.97f),
        CardBg = new(0.11f, 0.12f, 0.24f, 0.95f),
        CardBorder = new(0.35f, 0.75f, 0.55f, 0.35f),
        Accent = new(0.45f, 0.95f, 0.60f, 1f),
        Accent2 = new(0.95f, 0.45f, 0.80f, 1f),
        Good = new(0.30f, 1.00f, 0.55f, 1f),
        Warn = new(1.00f, 0.85f, 0.30f, 1f),
        Info = new(0.40f, 0.80f, 1.00f, 1f),
        Bad = new(1.00f, 0.30f, 0.45f, 1f),
        Text = new(0.92f, 0.96f, 0.92f, 1f),
        Sub = new(0.62f, 0.72f, 0.68f, 1f),
        BannerText = new(0.94f, 1.00f, 0.94f, 1f),
        Button = new(0.16f, 0.17f, 0.34f, 1f),
        ButtonHover = new(0.22f, 0.23f, 0.45f, 1f),
        ButtonActive = new(0.13f, 0.14f, 0.28f, 1f),
        FrameBg = new(0.15f, 0.16f, 0.32f, 1f),
        FrameHover = new(0.20f, 0.21f, 0.40f, 1f),
        TitleBg = new(0.08f, 0.09f, 0.18f, 1f),
        Tab = new(0.13f, 0.14f, 0.28f, 1f),
        TabHover = new(0.22f, 0.23f, 0.45f, 1f),
        TabActive = new(0.28f, 0.29f, 0.55f, 1f),
        Header = new(0.16f, 0.17f, 0.34f, 1f),
        HeaderHover = new(0.22f, 0.23f, 0.45f, 1f),
        HeaderActive = new(0.25f, 0.26f, 0.50f, 1f),
        BannerA = new(0.12f, 0.14f, 0.32f, 1f),
        BannerB = new(0.07f, 0.08f, 0.20f, 1f),
    };

    /// <summary>简约风（浅灰白 + 单蓝强调）</summary>
    private static ThemePalette Minimal() => new()
    {
        // 观感适配：窗底略深衬白卡、输入框底深于卡面、警示色加深保证浅底对比
        WindowBg = new(0.93f, 0.94f, 0.96f, 0.97f),
        CardBg = new(1.00f, 1.00f, 1.00f, 0.95f),
        CardBorder = new(0.72f, 0.74f, 0.78f, 0.55f),
        Accent = new(0.20f, 0.45f, 0.85f, 1f),
        Accent2 = new(0.45f, 0.50f, 0.58f, 1f),
        Good = new(0.20f, 0.60f, 0.35f, 1f),
        Warn = new(0.62f, 0.42f, 0.10f, 1f),
        Info = new(0.20f, 0.45f, 0.85f, 1f),
        Bad = new(0.75f, 0.25f, 0.25f, 1f),
        Text = new(0.15f, 0.16f, 0.18f, 1f),
        Sub = new(0.42f, 0.44f, 0.48f, 1f),
        BannerText = new(0.15f, 0.16f, 0.18f, 1f),
        Button = new(0.88f, 0.89f, 0.91f, 1f),
        ButtonHover = new(0.80f, 0.81f, 0.84f, 1f),
        ButtonActive = new(0.74f, 0.75f, 0.78f, 1f),
        FrameBg = new(0.90f, 0.91f, 0.93f, 1f),
        FrameHover = new(0.85f, 0.86f, 0.89f, 1f),
        TitleBg = new(0.85f, 0.86f, 0.88f, 1f),
        Tab = new(0.90f, 0.90f, 0.92f, 1f),
        TabHover = new(0.80f, 0.81f, 0.84f, 1f),
        TabActive = new(0.72f, 0.74f, 0.80f, 1f),
        Header = new(0.88f, 0.89f, 0.91f, 1f),
        HeaderHover = new(0.80f, 0.81f, 0.84f, 1f),
        HeaderActive = new(0.76f, 0.77f, 0.81f, 1f),
        BannerA = new(0.90f, 0.91f, 0.93f, 1f),
        BannerB = new(0.82f, 0.83f, 0.86f, 1f),
    };
}
