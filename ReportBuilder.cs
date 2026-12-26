using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace TreasureHunter;

/// <summary>
/// 报表生成 - 整合版报表（分层掉落+路线+额外+招募）
/// 掉落用简称×数量，按层分组；包含项受统计类开关控制
/// </summary>
public static class ReportBuilder
{
    /// <summary>物品简称表</summary>
    private static readonly Dictionary<string, string> Abbrev = new()
    {
        { "鞣革制的隐藏地图", "单人绿" },
        { "深层传送魔纹的地图", "深层绿" },
        { "纳夏薄绢", "纳夏薄绢" },
        { "附魔榆木木材", "附魔木" },
        { "后臀革", "后臀" },
        { "顺柔剂", "顺柔" },
        { "南洋织物", "南洋" },
        { "小牛皮", "小牛皮" },
        { "前沿布料", "前沿" },
        { "古菩台灯", "古菩灯" },
        { "黄金大河狸", "大河狸" },
        { "金鲶", "金鲶" },
        { "开心布", "开心布" },
        { "仙子族之翼", "仙子翼" },
        { "管弦乐琴乐谱：诙谐的笑谈", "谱：笑谈" },
        { "面部配饰：豹目眼镜", "面：豹眼镜" },
        { "健身地垫", "健身地垫" },
        { "永护塔路灯", "永护灯" },
        { "能量饮料GG", "饮料GG" },
        { "管弦乐琴乐谱：铭记", "谱：铭记" },
        { "羊角笛", "羊角笛" },
        { "面部配饰：战术护目镜", "面：战术护目镜" },
        { "面部配饰：教授眼镜", "面：教授眼镜" },
        { "火炬", "火炬" },
        { "小小羊", "小小羊" },
        { "索取小猫", "索取小猫" },
        { "神话传令官布料", "神话传令官布料" },
        { "运动布", "运动布" },
        { "靛蓝斜纹布", "靛蓝斜纹布" },
        { "半角菌", "半角菌" },
        { "幻梦武器箱", "幻梦武器箱" },
    };

    private static string Name(string item) => Abbrev.TryGetValue(item, out var a) ? a : item;

    private static string ItemLine(Dictionary<string, int> items) =>
        string.Join("　", items.Where(kv => kv.Value > 0).Select(kv => $"{Name(kv.Key)}×{kv.Value}"));

    /// <summary>报表只输出特殊掉落物时过滤</summary>
    private static Dictionary<string, int> Filter(Configuration cfg, Dictionary<string, int> src) =>
        cfg.ReportOnlySpecial
            ? src.Where(kv => cfg.IsSpecial(kv.Key)).ToDictionary(kv => kv.Key, kv => kv.Value)
            : src;

    public static List<string> Build(TreasureData d, Configuration cfg)
    {
        var lines = new List<string>
        {
            $"图数：{d.MapNum}　绿图：{d.GreenMapNum}　洞数：{d.PortalNum}　底数：{d.BottomNum}"
        };

        // 神殿（6.5）
        if (cfg.ReportIncludeTemple && d.TempleNum > 0)
        {
            lines.Add($"神殿：{d.TempleNum}　下/小梦：{d.Floor("下/小梦")}　中/中梦：{d.Floor("中/中梦")}　上/大梦：{d.Floor("上/大梦")}　变动：{d.Floor("变动")}　特/奇梦：{d.Floor("特/奇梦")}");
        }

        // 运河/选门（6.6）
        if (cfg.ReportIncludeCanal)
        {
            foreach (var key in new[] { "G8", "G10", "G12", "G14", "G17" })
            {
                if (!d.Tiers.TryGetValue(key, out var t)) continue;
                if (t.DoorRuns.Count > 0)
                    foreach (var run in t.DoorRuns)
                    {
                        var sp = run.Split(new[] { ' ' }, 2);
                        lines.Add(sp.Length == 2 ? $"[{sp[0]}]{TreasureData.TierMapName(key)}: {sp[1]}" : $"[]{TreasureData.TierMapName(key)}: {run}");
                    }
                if (t.XmBottom > 0)
                    lines.Add($"{key}选门底数：{t.XmBottom}");
                if (t.ZpBottom > 0)
                    lines.Add($"{key}转盘底数：{t.ZpBottom}");
            }
            if (d.Tiers.TryGetValue("G15", out var g15) && g15.ZpBottom > 0)
                lines.Add($"G15转盘底数：{g15.ZpBottom}");
            if (d.Tiers.TryGetValue("G18", out var g18) && g18.ZpBottom > 0)
                lines.Add($"G18转盘底数：{g18.ZpBottom}");
            if (d.Tiers.TryGetValue("绿图", out var lv))
            {
                if (lv.DoorRuns.Count > 0)
                    foreach (var run in lv.DoorRuns)
                    {
                        var sp = run.Split(new[] { ' ' }, 2);
                        lines.Add(sp.Length == 2 ? $"[{sp[0]}]深层运河: {sp[1]}" : $"[]深层运河: {run}");
                    }
                if (lv.ZpBottom > 0)
                    lines.Add($"绿图底数：{lv.ZpBottom}");
            }
        }

        // 额外（6.8）
        if (cfg.ReportIncludeExtra &&
            (d.OnionSuccess + d.OnionFail + d.TuanSuccess + d.TuanFail + d.ElephantSuccess + d.ElephantFail) > 0)
        {
            lines.Add($"额外：洋葱 {d.OnionSuccess}/{d.OnionFail}　宝团 {d.TuanSuccess}/{d.TuanFail}　大象 {d.ElephantSuccess}/{d.ElephantFail}");
        }

        // 招募（6.7）
        if (cfg.ReportIncludeRecruitment && !string.IsNullOrEmpty(d.RecruitmentText) && d.RecruitmentText != "无留言")
            lines.Add($"招募信息：《 {d.RecruitmentText}》");

        // 掉落内容
        bool anyDrop = false;
        var global = ItemLine(Filter(cfg, d.Items));
        if (global.Length > 0) { lines.Add($"本次掉落内容：{global}"); anyDrop = true; }
        foreach (var key in new[] { "G10", "G12", "G14", "G15", "G17", "G18" })
        {
            if (!d.Tiers.TryGetValue(key, out var t)) continue;
            var line = ItemLine(Filter(cfg, t.Items));
            if (line.Length > 0) { lines.Add($"本次{key}掉落内容：{line}"); anyDrop = true; }
        }
        if (!anyDrop) lines.Add("暂无值钱掉落记录");

        // 金币与盈亏
        lines.Add($"系统金：{d.Gil:N0} G");
        lines.Add($"工资支出：{d.WageCost(cfg):N0} G（{(cfg.WageModuleEnabled ? "推算" : "交易记录")}）");
        lines.Add($"传送费：{d.TeleportCost:N0} G　购买地图：{d.MapPurchaseCost:N0} G");
        if (cfg.WageModuleEnabled && cfg.AdditionalCost > 0)
            lines.Add($"附加成本：{cfg.AdditionalCost * 10000:N0} G");
        double rev = d.CalculateRevenue(cfg), cost = d.CalculateCost(cfg), profit = rev - cost;
        lines.Add($"收入：{rev:N0} G　成本：{cost:N0} G　盈亏：{(profit >= 0 ? "+" : "")}{profit:N0} G");

        return lines;
    }

    public static string BuildText(TreasureData d, Configuration cfg)
    {
        var sb = new StringBuilder();
        foreach (var l in Build(d, cfg)) sb.AppendLine(l);
        return sb.ToString();
    }
}
