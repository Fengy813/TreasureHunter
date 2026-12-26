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
        bool ch = ImGui.InputText(id, ref s, max);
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
}
