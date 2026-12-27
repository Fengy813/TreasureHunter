using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace TreasureHunter;

/// <summary>
/// 输入控件自适应工具 - 宽度随输入值内容自由伸缩
/// </summary>
public static class UiUtil
{
    private static string Fmt(double v, string fmt) => fmt switch
    {
        "%.0f" => v.ToString("F0"),
        "%.1f" => v.ToString("F1"),
        "%.2f" => v.ToString("F2"),
        _ => v.ToString("F2"),
    };

    public static float TextWidth(string s, float min, float pad) =>
        Math.Max(min, ImGui.CalcTextSize(s).X + pad);

    /// <summary>宽度随数值位数伸缩的 double 输入框</summary>
    public static bool InputDouble(string id, ref double v, string fmt, float minW, float u, double step = 0, double stepFast = 0)
    {
        // 步进按钮约占 2×22px＋框padding，预留充足避免截字
        float pad = (step != 0 ? 72 : 26) * u;
        ImGui.PushItemWidth(TextWidth(Fmt(v, fmt), minW, pad));
        bool ch = ImGui.InputDouble(id, ref v, step, stepFast, fmt);
        ImGui.PopItemWidth();
        return ch;
    }

    /// <summary>宽度随数值位数伸缩的 int 输入框</summary>
    public static bool InputInt(string id, ref int v, float minW, float u, int step = 0, int stepFast = 0)
    {
        float pad = (step != 0 ? 72 : 26) * u;
        ImGui.PushItemWidth(TextWidth(v.ToString(), minW, pad));
        bool ch = ImGui.InputInt(id, ref v, step, stepFast);
        ImGui.PopItemWidth();
        return ch;
    }

    /// <summary>宽度随文本长度伸缩的文本输入框（带上限防溢出）</summary>
    public static bool InputText(string id, ref string s, int max, float minW, float u, float cap = 420)
    {
        float w = Math.Min(cap * u, TextWidth(s ?? "", minW, 26 * u));
        ImGui.PushItemWidth(w);
        string tmp = s ?? "";
        bool ch = ImGui.InputText(id, ref tmp, max);
        if (ch) s = tmp;
        ImGui.PopItemWidth();
        return ch;
    }

    /// <summary>宽度随文字字数自适应的按钮</summary>
    public static bool Button(string label, float u, float minW = 0)
    {
        var sz = ImGui.CalcTextSize(label) + new Vector2(20 * u, 10 * u);
        if (minW > 0) sz.X = Math.Max(sz.X, minW * u);
        return ImGui.Button(label, sz);
    }

    /// <summary>推入完整 chrome 配色（脱离卫月全局样式影响）</summary>
    public static void PushChrome(Vector4 bg, Vector4 border, Vector4 accent, Vector4 accent2, Vector4 text, Vector4 sub)
    {
        ImGui.PushStyleColor(ImGuiCol.TitleBg, bg);
        ImGui.PushStyleColor(ImGuiCol.TitleBgCollapsed, bg);
        ImGui.PushStyleColor(ImGuiCol.ScrollbarBg, bg);
        ImGui.PushStyleColor(ImGuiCol.ScrollbarGrab, new Vector4(accent2.X, accent2.Y, accent2.Z, 0.5f));
        ImGui.PushStyleColor(ImGuiCol.ScrollbarGrabHovered, new Vector4(accent2.X, accent2.Y, accent2.Z, 0.7f));
        ImGui.PushStyleColor(ImGuiCol.ScrollbarGrabActive, accent2);
        ImGui.PushStyleColor(ImGuiCol.Separator, border);
        ImGui.PushStyleColor(ImGuiCol.SeparatorHovered, new Vector4(accent.X, accent.Y, accent.Z, 0.6f));
        ImGui.PushStyleColor(ImGuiCol.SeparatorActive, accent);
        ImGui.PushStyleColor(ImGuiCol.Text, text);
        ImGui.PushStyleColor(ImGuiCol.TextDisabled, sub);
        ImGui.PushStyleColor(ImGuiCol.TextSelectedBg, new Vector4(accent.X, accent.Y, accent.Z, 0.35f));
        ImGui.PushStyleColor(ImGuiCol.ModalWindowDimBg, new Vector4(0, 0, 0, 0.5f));
        ImGui.PushStyleColor(ImGuiCol.ResizeGrip, new Vector4(accent2.X, accent2.Y, accent2.Z, 0.3f));
        ImGui.PushStyleColor(ImGuiCol.ResizeGripHovered, new Vector4(accent2.X, accent2.Y, accent2.Z, 0.6f));
        ImGui.PushStyleColor(ImGuiCol.ResizeGripActive, accent2);
        ImGui.PushStyleColor(ImGuiCol.SliderGrab, accent);
        ImGui.PushStyleColor(ImGuiCol.SliderGrabActive, accent2);
    }

    public static void PopChrome() => ImGui.PopStyleColor(18);

    /// <summary>
    /// 全量主题推送：覆盖所有 ImGuiCol 与关键 ImGuiStyleVar，
    /// 使插件观感完全独立于卫月全局样式
    /// </summary>
    public static int PushFullTheme(ThemePalette t)
    {
        Vector4 Mix(Vector4 a, Vector4 b, float k) => new(
            a.X + (b.X - a.X) * k, a.Y + (b.Y - a.Y) * k, a.Z + (b.Z - a.Z) * k, a.W + (b.W - a.W) * k);
        Vector4 Alpha(Vector4 c, float w) => new(c.X, c.Y, c.Z, w);

        Vector4 Map(ImGuiCol c) => c switch
        {
            ImGuiCol.WindowBg or ImGuiCol.PopupBg or ImGuiCol.MenuBarBg => t.WindowBg,
            ImGuiCol.ChildBg => t.CardBg,
            ImGuiCol.Border => t.CardBorder,
            ImGuiCol.BorderShadow => new Vector4(0, 0, 0, 0),
            ImGuiCol.TitleBg or ImGuiCol.TitleBgCollapsed => Mix(t.WindowBg, new Vector4(0, 0, 0, 1), 0.25f),
            ImGuiCol.TitleBgActive => t.TitleBg,
            ImGuiCol.ScrollbarBg => t.WindowBg,
            ImGuiCol.ScrollbarGrab => Alpha(t.Accent2, 0.5f),
            ImGuiCol.ScrollbarGrabHovered => Alpha(t.Accent2, 0.7f),
            ImGuiCol.ScrollbarGrabActive => t.Accent2,
            ImGuiCol.CheckMark or ImGuiCol.SliderGrab => t.Accent,
            ImGuiCol.SliderGrabActive => t.Accent2,
            ImGuiCol.Button => t.Button,
            ImGuiCol.ButtonHovered => t.ButtonHover,
            ImGuiCol.ButtonActive => t.ButtonActive,
            ImGuiCol.FrameBg => t.FrameBg,
            ImGuiCol.FrameBgHovered => t.FrameHover,
            ImGuiCol.FrameBgActive => Mix(t.FrameHover, t.Accent, 0.25f),
            ImGuiCol.Tab or ImGuiCol.TabUnfocused => t.Tab,
            ImGuiCol.TabHovered => t.TabHover,
            ImGuiCol.TabActive or ImGuiCol.TabUnfocusedActive => t.TabActive,
            ImGuiCol.Header => t.Header,
            ImGuiCol.HeaderHovered => t.HeaderHover,
            ImGuiCol.HeaderActive => t.HeaderActive,
            ImGuiCol.Separator => t.CardBorder,
            ImGuiCol.SeparatorHovered => Alpha(t.Accent, 0.6f),
            ImGuiCol.SeparatorActive => t.Accent,
            ImGuiCol.ResizeGrip => Alpha(t.Accent2, 0.3f),
            ImGuiCol.ResizeGripHovered => Alpha(t.Accent2, 0.6f),
            ImGuiCol.ResizeGripActive => t.Accent2,
            ImGuiCol.Text => t.Text,
            ImGuiCol.TextDisabled => t.Sub,
            ImGuiCol.TextSelectedBg => Alpha(t.Accent, 0.35f),
            ImGuiCol.DragDropTarget => t.Accent,
            ImGuiCol.NavHighlight or ImGuiCol.NavWindowingHighlight => Alpha(t.Accent, 0.8f),
            ImGuiCol.NavWindowingDimBg or ImGuiCol.ModalWindowDimBg => new Vector4(0, 0, 0, 0.5f),
            ImGuiCol.PlotLines => t.Accent2,
            ImGuiCol.PlotHistogram => t.Accent,
            ImGuiCol.TableHeaderBg => t.CardBg,
            ImGuiCol.TableBorderStrong => t.CardBorder,
            ImGuiCol.TableBorderLight => Alpha(t.CardBorder, 0.4f),
            ImGuiCol.TableRowBg => new Vector4(0, 0, 0, 0),
            ImGuiCol.TableRowBgAlt => Alpha(t.CardBg, 0.5f),
            ImGuiCol.DockingPreview => Alpha(t.Accent, 0.3f),
            ImGuiCol.DockingEmptyBg => t.WindowBg,
            _ => t.Text,
        };

        int colors = 0;
        for (int i = 0; i < (int)ImGuiCol.Count; i++)
        {
            ImGui.PushStyleColor((ImGuiCol)i, Map((ImGuiCol)i));
            colors++;
        }

        int vars = 0;
        void V(ImGuiStyleVar v, float x) { ImGui.PushStyleVar(v, x); vars++; }
        void V2(ImGuiStyleVar v, Vector2 x) { ImGui.PushStyleVar(v, x); vars++; }
        V(ImGuiStyleVar.WindowRounding, t.WindowRounding);
        V(ImGuiStyleVar.ChildRounding, t.ChildRounding);
        V(ImGuiStyleVar.FrameRounding, t.FrameRounding);
        V(ImGuiStyleVar.PopupRounding, t.FrameRounding);
        V(ImGuiStyleVar.ScrollbarRounding, t.FrameRounding);
        V(ImGuiStyleVar.GrabRounding, t.FrameRounding);
        V(ImGuiStyleVar.TabRounding, t.TabRounding);
        V(ImGuiStyleVar.WindowBorderSize, 1);
        V(ImGuiStyleVar.ChildBorderSize, 1);
        V(ImGuiStyleVar.PopupBorderSize, 1);
        V(ImGuiStyleVar.FrameBorderSize, 0);
        V2(ImGuiStyleVar.WindowPadding, new Vector2(8, 8));
        V2(ImGuiStyleVar.FramePadding, new Vector2(6, 4));
        V2(ImGuiStyleVar.ItemSpacing, t.Spacing);
        V2(ImGuiStyleVar.ItemInnerSpacing, new Vector2(4, 4));
        V(ImGuiStyleVar.IndentSpacing, 16);
        V(ImGuiStyleVar.ScrollbarSize, 12);
        V(ImGuiStyleVar.GrabMinSize, 8);
        V2(ImGuiStyleVar.CellPadding, new Vector2(4, 2));
        return colors + vars;
    }

    public static void PopFullTheme(int pushed, int varCount = 19)
    {
        ImGui.PopStyleVar(varCount);
        ImGui.PopStyleColor(pushed - varCount);
    }
}
