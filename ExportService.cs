using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using Dalamud.Plugin.Services;
using Newtonsoft.Json;

namespace TreasureHunter;

/// <summary>
/// 成果导出服务 — CSV/TXT/观测站队列/自检报告
/// </summary>
public class ExportService
{
    private readonly IChatGui _chatGui;
    private readonly IObjectTable _objectTable;
    private readonly IPartyList _partyList;
    private readonly string _configDir;

    public ExportService(IChatGui chatGui, IObjectTable objectTable, IPartyList partyList, string configDir)
    {
        _chatGui = chatGui;
        _objectTable = objectTable;
        _partyList = partyList;
        _configDir = configDir;
    }

    public string ExportDir
    {
        get
        {
            var dir = Path.Combine(_configDir, "exports");
            Directory.CreateDirectory(dir);
            return dir;
        }
    }

    /// <summary>导出分段历史为 CSV（UTF8 BOM，Excel 可直接打开）</summary>
    public void ExportCsv(Configuration config, TreasureData data)
    {
        try
        {
            var sb = new StringBuilder();
            sb.AppendLine("时间,地图数,绿图数,洞数,底数,神殿数,洋葱成功,洋葱失败,宝团成功,宝团失败,大象成功,大象失败,系统金(G),工资交易(G),工资支出(G),传送费(G),买图(G),收入(G),成本(G),盈亏(G),物品,路线");

            var rows = config.SavedSnapshots;
            if (rows.Count == 0)
                rows = new List<SessionSnapshot> { data.CreateSnapshot(config) };

            foreach (var s in rows)
            {
                sb.AppendLine(string.Join(",",
                    s.Time.ToString("yyyy-MM-dd HH:mm:ss"),
                    s.MapNum, s.GreenMapNum, s.PortalNum, s.BottomNum, s.TempleNum,
                    s.OnionSuccess, s.OnionFail, s.TuanSuccess, s.TuanFail, s.ElephantSuccess, s.ElephantFail,
                    s.Gil.ToString("F0"), s.WageIncome.ToString("F0"),
                    s.WageCost.ToString("F0"), s.TeleportCost.ToString("F0"), s.MapPurchaseCost.ToString("F0"),
                    s.Revenue.ToString("F0"), s.Cost.ToString("F0"), s.Profit.ToString("F0"),
                    CsvField(string.Join(" / ", s.Items)),
                    CsvField(TreasureData.FormatRouteSummary(s.RouteSummary))));
            }

            var path = Path.Combine(ExportDir, $"挖宝会计_{DateTime.Now:yyyyMMdd_HHmmss}.csv");
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
            _chatGui.Print($"[挖宝会计] CSV已导出: {path}");
        }
        catch (Exception ex)
        {
            _chatGui.Print($"[挖宝会计] 导出CSV失败: {ex.Message}");
        }
    }

    /// <summary>导出当前报表为 TXT</summary>
    public void ExportTxt(Configuration config, TreasureData data)
    {
        try
        {
            var text = $"挖宝会计报表 {DateTime.Now:yyyy-MM-dd HH:mm:ss}\n" + ReportBuilder.BuildText(data, config);
            var path = Path.Combine(ExportDir, $"挖宝报表_{DateTime.Now:yyyyMMdd_HHmmss}.txt");
            File.WriteAllText(path, text, new UTF8Encoding(true));
            _chatGui.Print($"[挖宝会计] 报表已导出: {path}");
        }
        catch (Exception ex)
        {
            _chatGui.Print($"[挖宝会计] 导出TXT失败: {ex.Message}");
        }
    }

    /// <summary>导出观测站待传队列</summary>
    public void ExportSiteQueue(SiteApi api)
    {
        try
        {
            Directory.CreateDirectory(ExportDir);
            var path = Path.Combine(ExportDir, $"观测站待传_{DateTime.Now:yyyyMMdd_HHmmss}.json");
            File.WriteAllText(path, api.ExportJson());
            _chatGui.Print($"[挖宝会计] 待传队列已导出: {path}");
        }
        catch (Exception ex) { _chatGui.Print($"[挖宝会计] 导出失败: {ex.Message}"); }
    }

    /// <summary>采集自检报告</summary>
    public void ExportSelfCheck(Configuration config, TreasureData data, SiteApi api, PacketObserver observer)
    {
        try
        {
            Directory.CreateDirectory(ExportDir);
            var ts = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            var party = new List<object>();
            var self = _objectTable.LocalPlayer;
            if (self != null)
                party.Add(new { index = -1, entityId = ((uint)self.GameObjectId).ToString("X8"), name = self.Name.TextValue, role = "self" });
            for (var i = 0; i < _partyList.Length; i++)
            {
                var m = _partyList[i];
                if (m == null) continue;
                party.Add(new { index = i, entityId = m.EntityId.ToString("X8"), name = m.Name.TextValue, world = m.World.Value.Name.ToString() });
            }
            var layers = data.SiteVisibleLayers.Select(l => new
            {
                l.layer_num, l.monster, l.monsters, l.special_monsters, l.items,
                door = new
                {
                    l.chosen_door,
                    l.door_source,
                    success = l.success switch
                    {
                        TreasureData.DoorResult.Success => "success",
                        TreasureData.DoorResult.Fail => "fail",
                        TreasureData.DoorResult.Unknown => "unknown",
                        _ => "pending",
                    },
                    l.door_time,
                },
                greed = new { l.greed_item, l.greed_result },
                l.transform,
            });
            var report = new
            {
                time = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                plugin_version = typeof(Plugin).Assembly.GetName().Version?.ToString(),
                game_version = GameVersion(),
                modes = new
                {
                    config.SiteAutoDoor, config.SiteUploadEnabled, config.SendBackend,
                    config.PacketObserveEnabled, config.PacketObserveConsent, config.PacketRawCapture,
                },
                observer = new { observer.Status, observer.Captured },
                party_ids_format_note = "EntityId 十六进制8位，与 ACT PartyList(11|…|id) 同源同值；有队伍列表取成员ID，无列表回退自己ID；去空/校验/大写/去重/最多8个/升序", 
                party,
                task = new
                {
                    map_id = data.SiteMapId,
                    layers,
                },
                pending_count = api.PendingCount,
                request_example = data.SiteLastTask != null ? api.BuildEnvelope(data.SiteLastTask) : null,
                chat_timeline = data.Events.TakeLast(200).Select(e => new { e.Time, type = e.Type.ToString(), e.Description }),
            };
            var json = JsonConvert.SerializeObject(report, Formatting.Indented);
            var path = Path.Combine(ExportDir, $"采集自检_{ts}.json");
            File.WriteAllText(path, json);
            _chatGui.Print($"[挖宝会计] 自检报告已导出: {path}");
        }
        catch (Exception ex) { _chatGui.Print($"[挖宝会计] 自检导出失败: {ex.Message}"); }
    }

    /// <summary>打开导出目录</summary>
    public void OpenExportFolder()
    {
        try
        {
            Process.Start(new ProcessStartInfo { FileName = ExportDir, UseShellExecute = true });
        }
        catch (Exception ex)
        {
            _chatGui.Print($"[挖宝会计] 打开目录失败: {ex.Message}");
        }
    }

    private static unsafe string GameVersion() =>
        FFXIVClientStructs.FFXIV.Client.System.Framework.Framework.Instance()->GameVersionString.ToString();

    private static string CsvField(string s)
    {
        if (string.IsNullOrEmpty(s)) return "\"\"";
        return "\"" + s.Replace("\"", "\"\"") + "\"";
    }
}
