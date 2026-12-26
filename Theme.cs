using System.Collections.Generic;
using System.Numerics;

namespace TreasureHunter;

/// <summary>
/// 主题调色板 - 碧蓝档案 / 终末地 两种风格
/// 主题只改变配色与圆角语言；字体/分辨率适配等布局参数保持统一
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

    /// <summary>横幅样式：2=碧蓝档案 3=终末地</summary>
    public int BannerStyle = 2;
    public float WindowRounding = 6f, FrameRounding = 4f, ChildRounding = 4f, TabRounding = 2f;
    public Vector2 Spacing = new(8, 6);
    public float FontMul = 1f;
    public bool MonoNumbers = false;

    public static ThemePalette Get(int theme) => theme switch { 1 => Endfield(), 2 => Dark(), _ => BlueArchive() };

    /// <summary>主题3：深色现代（炭黑底+青绿强调+柔和语义色）</summary>
    private static ThemePalette Dark() => new()
    {
        WindowBg = new(0.078f, 0.086f, 0.102f, 0.97f),
        CardBg = new(0.118f, 0.129f, 0.149f, 0.96f),
        CardBorder = new(0.180f, 0.200f, 0.231f, 0.65f),
        Accent = new(0.310f, 0.820f, 0.773f, 1f),
        Accent2 = new(0.545f, 0.639f, 0.851f, 1f),
        Good = new(0.42f, 0.78f, 0.55f, 1f),
        Warn = new(0.95f, 0.76f, 0.35f, 1f),
        Info = new(0.45f, 0.72f, 0.95f, 1f),
        Bad = new(0.92f, 0.45f, 0.45f, 1f),
        Text = new(0.902f, 0.910f, 0.922f, 1f),
        Sub = new(0.604f, 0.663f, 0.702f, 1f),
        BannerText = new(0.902f, 0.910f, 0.922f, 1f),
        Button = new(0.16f, 0.18f, 0.21f, 1f),
        ButtonHover = new(0.22f, 0.25f, 0.29f, 1f),
        ButtonActive = new(0.28f, 0.32f, 0.37f, 1f),
        FrameBg = new(0.14f, 0.15f, 0.18f, 1f),
        FrameHover = new(0.19f, 0.21f, 0.25f, 1f),
        TitleBg = new(0.10f, 0.11f, 0.13f, 1f),
        Tab = new(0.13f, 0.14f, 0.17f, 1f),
        TabHover = new(0.20f, 0.23f, 0.27f, 1f),
        TabActive = new(0.22f, 0.28f, 0.32f, 1f),
        Header = new(0.16f, 0.18f, 0.21f, 1f),
        HeaderHover = new(0.22f, 0.25f, 0.29f, 1f),
        HeaderActive = new(0.28f, 0.32f, 0.37f, 1f),
        BannerA = new(0.10f, 0.12f, 0.15f, 1f),
        BannerB = new(0.14f, 0.17f, 0.21f, 1f),
        BannerStyle = 4,
        WindowRounding = 8f,
        FrameRounding = 6f,
        ChildRounding = 6f,
        TabRounding = 4f,
        Spacing = new Vector2(8, 6),
        FontMul = 1f,
        MonoNumbers = true,
    };

    /// <summary>碧蓝档案：天蓝操作面 + 白内容卡 + 藏青标题 + 黄少量强调</summary>
    private static ThemePalette BlueArchive() => new()
    {
        WindowBg = new(0.918f, 0.957f, 1.000f, 0.97f),
        CardBg = new(1.000f, 1.000f, 1.000f, 0.95f),
        CardBorder = new(0.800f, 0.880f, 0.960f, 0.60f),
        Accent = new(0.447f, 0.855f, 1.000f, 1f),   // #72DAFF
        Accent2 = new(0.176f, 0.298f, 0.447f, 1f),  // #2D4C72
        Good = new(0.13f, 0.52f, 0.32f, 1f),
        Warn = new(1.000f, 0.827f, 0.251f, 1f),     // #FFD340
        Info = new(0.20f, 0.55f, 0.80f, 1f),
        Bad = new(0.72f, 0.22f, 0.26f, 1f),
        Text = new(0.176f, 0.298f, 0.447f, 1f),
        Sub = new(0.45f, 0.55f, 0.68f, 1f),
        BannerText = new(0.176f, 0.298f, 0.447f, 1f),
        Button = new(0.85f, 0.95f, 1.00f, 1f),
        ButtonHover = new(0.75f, 0.92f, 1.00f, 1f),
        ButtonActive = new(0.65f, 0.88f, 1.00f, 1f),
        FrameBg = new(0.96f, 0.98f, 1.00f, 1f),
        FrameHover = new(0.90f, 0.95f, 1.00f, 1f),
        TitleBg = new(0.85f, 0.95f, 1.00f, 1f),
        Tab = new(0.96f, 0.98f, 1.00f, 1f),
        TabHover = new(0.75f, 0.92f, 1.00f, 1f),
        TabActive = new(0.447f, 0.855f, 1.000f, 1f),
        Header = new(0.85f, 0.95f, 1.00f, 1f),
        HeaderHover = new(0.75f, 0.92f, 1.00f, 1f),
        HeaderActive = new(0.65f, 0.88f, 1.00f, 1f),
        BannerA = new(1.00f, 1.00f, 1.00f, 1f),
        BannerB = new(0.918f, 0.957f, 1.000f, 1f),
        BannerStyle = 2,
        WindowRounding = 6f,
        FrameRounding = 4f,
        ChildRounding = 4f,
        TabRounding = 2f,
        Spacing = new Vector2(8, 6),
        FontMul = 1f,
        MonoNumbers = false,
    };

    /// <summary>终末地：亮黄 + 黑 + 灰白工业条带，锐利直角</summary>
    private static ThemePalette Endfield() => new()
    {
        WindowBg = new(0.96f, 0.96f, 0.95f, 0.97f),
        CardBg = new(1.00f, 1.00f, 1.00f, 0.96f),
        CardBorder = new(0.75f, 0.75f, 0.72f, 0.60f),
        Accent = new(0.96f, 0.90f, 0.00f, 1f),
        Accent2 = new(0.08f, 0.08f, 0.08f, 1f),
        Good = new(0.10f, 0.45f, 0.22f, 1f),
        Warn = new(0.80f, 0.52f, 0.00f, 1f),
        Info = new(0.20f, 0.30f, 0.40f, 1f),
        Bad = new(0.68f, 0.15f, 0.15f, 1f),
        Text = new(0.08f, 0.08f, 0.08f, 1f),
        Sub = new(0.45f, 0.45f, 0.45f, 1f),
        BannerText = new(0.08f, 0.08f, 0.08f, 1f),
        Button = new(0.96f, 0.90f, 0.00f, 1f),
        ButtonHover = new(1.00f, 0.95f, 0.20f, 1f),
        ButtonActive = new(0.85f, 0.80f, 0.00f, 1f),
        FrameBg = new(0.93f, 0.93f, 0.92f, 1f),
        FrameHover = new(0.88f, 0.88f, 0.86f, 1f),
        TitleBg = new(0.96f, 0.90f, 0.00f, 1f),
        Tab = new(0.93f, 0.93f, 0.92f, 1f),
        TabHover = new(0.88f, 0.88f, 0.86f, 1f),
        TabActive = new(0.96f, 0.90f, 0.00f, 1f),
        Header = new(0.93f, 0.93f, 0.92f, 1f),
        HeaderHover = new(0.88f, 0.88f, 0.86f, 1f),
        HeaderActive = new(0.90f, 0.85f, 0.00f, 1f),
        BannerA = new(0.96f, 0.90f, 0.00f, 1f),
        BannerB = new(0.96f, 0.90f, 0.00f, 1f),
        BannerStyle = 3,
        WindowRounding = 0f,
        FrameRounding = 0f,
        ChildRounding = 0f,
        TabRounding = 0f,
        Spacing = new Vector2(6, 4),
        FontMul = 1f,
        MonoNumbers = true,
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
}
