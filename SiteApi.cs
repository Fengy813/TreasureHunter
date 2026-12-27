using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using Dalamud.Plugin.Services;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace TreasureHunter;

/// <summary>
/// 宝库观测站开放API对接（schema v2 / X-API-Key 通道）
/// 密钥内嵌混淆存储，不在UI/日志明文展示；来源由密钥绑定，请求体不带 source
/// </summary>
public class SiteApi
{
    /// <summary>测试期硬锁：false=禁止任何上传（开关置灰），仅本地暂存/导出</summary>
    public const bool UploadAllowed = false;

    private const string UploadUrl = "https://heikadi.top/FF14ds/WBKJ/deep/upload.php";
    private const string RecommendUrl = "https://heikadi.top/FF14ds/WBKJ/deep/recommend.php";

    // XOR(0x5A + i%7) 混淆后的密钥 blob（运行时解码，不落明文）
    private const string ObfKey = "LDMDOD1uVD5vZGpvbQZsYjpvbWdSbjpkaTtnAms5ZDk8aFJsbGU7P2oBam89OzppUWlq";

    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };

    private readonly Configuration _cfg;
    private readonly IPluginLog _log;
    private readonly string _queuePath;
    private readonly List<TreasureData.SiteTask> _pending = new();
    private DateTime _lastSend = DateTime.MinValue;
    private int _retryAfter;

    public string Status { get; private set; } = "就绪";
    public bool Quarantined { get; private set; }
    public JObject? Recommend { get; private set; }
    public string DataVersion { get; private set; } = "";
    public int PendingCount => _pending.Count;

    public SiteApi(Configuration cfg, IPluginLog log, string configDir)
    {
        _cfg = cfg;
        _log = log;
        _queuePath = System.IO.Path.Combine(configDir, "pending_site_tasks.json");
        Load();
    }

    private static string Key()
    {
        var b = Convert.FromBase64String(ObfKey);
        for (var i = 0; i < b.Length; i++) b[i] ^= (byte)(0x5A + i % 7);
        return Encoding.UTF8.GetString(b);
    }

    private static string SourceVersion =>
        typeof(SiteApi).Assembly.GetName().Version?.ToString() ?? "1.0.0";

    #region 队列
    private void Load()
    {
        try
        {
            if (System.IO.File.Exists(_queuePath))
                _pending.AddRange(JsonConvert.DeserializeObject<List<TreasureData.SiteTask>>(
                    System.IO.File.ReadAllText(_queuePath)) ?? new());
        }
        catch (Exception ex) { _log.Debug($"待传队列读取失败: {ex.Message}"); }
    }

    private void Save()
    {
        try { System.IO.File.WriteAllText(_queuePath, JsonConvert.SerializeObject(_pending)); }
        catch (Exception ex) { _log.Debug($"待传队列保存失败: {ex.Message}"); }
    }

    public void Enqueue(TreasureData.SiteTask t)
    {
        _pending.Add(t);
        Save();
        if (!UploadAllowed) { Status = "测试期禁止上传，仅本地暂存"; return; }
        if (!_cfg.SiteConsentGiven) { Status = "未同意贡献，仅本地暂存"; return; }
        if (_cfg.SiteUploadEnabled && !Quarantined) _ = FlushAsync();
    }

    public void Clear()
    {
        _pending.Clear();
        Save();
    }

    public string ExportJson() => JsonConvert.SerializeObject(_pending, Formatting.Indented);
    #endregion

    #region 上传
    public async Task FlushAsync()
    {
        if (!UploadAllowed) { Status = "测试期禁止上传"; return; }
        if (!_cfg.SiteConsentGiven) { Status = "未同意贡献，停止上传"; return; }
        if (Quarantined) { Status = "来源被隔离，已停传"; return; }
        while (_pending.Count > 0)
        {
            var wait = Math.Max(_retryAfter, 1) - (int)(DateTime.Now - _lastSend).TotalSeconds;
            if (wait > 0) await Task.Delay(wait * 1000);
            _retryAfter = 0;
            _lastSend = DateTime.Now;

            var task = _pending[0];
            try
            {
                var payload = BuildPayload(task);
                using var req = new HttpRequestMessage(HttpMethod.Post, UploadUrl)
                {
                    Content = new StringContent(payload, Encoding.UTF8, "application/json"),
                };
                req.Headers.Add("X-API-Key", Key());
                req.Headers.Add("X-Source-Version", SourceVersion);
                req.Headers.Add("User-Agent", $"TreasureHunter/{SourceVersion}");
                var resp = await Http.SendAsync(req);
                var body = await resp.Content.ReadAsStringAsync();
                var jo = TryParse(body);
                var status = jo?["status"]?.ToString() ?? "";

                if (resp.IsSuccessStatusCode && (status == "success" || status == "merged"))
                {
                    _pending.RemoveAt(0);
                    Save();
                    Status = status == "merged" ? "已按层合并" : $"上传成功（余 {_pending.Count}）";
                    continue;
                }
                if (status == "ignored")
                {
                    Quarantined = true;
                    Status = "来源被停用/隔离，停止上传";
                    return;
                }
                if ((int)resp.StatusCode == 429)
                {
                    _retryAfter = (int?)resp.Headers.RetryAfter?.Delta?.TotalSeconds ?? 5;
                    Status = $"限速，{_retryAfter}s 后重试";
                    return;
                }
                if ((int)resp.StatusCode == 401 || (int)resp.StatusCode == 403)
                {
                    Status = "密钥被拒(401/403)，停止自动上传";
                    return;
                }
                Status = $"上传失败 {(int)resp.StatusCode}: {jo?["message"]}";
                return;
            }
            catch (Exception ex)
            {
                Status = "上传异常: " + ex.Message;
                return;
            }
        }
        Status = _pending.Count == 0 ? "队列已清空" : Status;
    }

    private static JObject? TryParse(string s)
    {
        try { return JObject.Parse(s); } catch { return null; }
    }

    /// <summary>组装 schema v2 请求体</summary>
    public string BuildPayload(TreasureData.SiteTask t)
    {
        var layers = t.layers.Select(l => new JObject
        {
            ["layer_num"] = l.layer_num,
            ["monster"] = l.monster,
            ["monsters"] = new JArray(l.monsters),
            ["monster_id"] = l.monster_id,
            ["special_monsters"] = new JArray(l.special_monsters.Select(o =>
            {
                var d = o as Dictionary<string, object>;
                return new JObject
                {
                    ["name"] = d?["name"]?.ToString() ?? "",
                    ["count"] = d != null && d.TryGetValue("count", out var c) ? Convert.ToInt32(c) : 1,
                };
            })),
            ["items"] = new JArray(l.items),
            ["door"] = t.mode == "plate" || l.chosen_door == null ? null : new JObject
            {
                ["chosen"] = l.chosen_door,
                ["result"] = l.success is bool b ? (b ? "success" : "fail") : "unknown",
                ["guaranteed"] = false,
                ["time"] = l.door_time,
            },
            ["plate"] = t.mode == "plate" ? new JObject
            {
                ["opened"] = l.plate_opened,
                ["result"] = l.plate_result ?? "unknown",
                ["rule_id"] = l.plate_rule,
            } : null,
            ["transform"] = l.transform,
            ["greed_item"] = l.greed_item,
            ["greed_result"] = l.greed_result,
        });
        var root = new JObject
        {
            ["schema"] = 2,
            ["map_id"] = t.map_id,
            ["zone_name"] = t.zone_name,
            ["mode"] = t.mode,
            ["door_count"] = t.door_count,
            ["start_time"] = t.start_time,
            ["end_time"] = t.end_time,
            ["end_reason"] = t.end_reason,
            ["contributor"] = string.IsNullOrWhiteSpace(_cfg.SiteContributor) ? "匿名" : _cfg.SiteContributor,
            ["party_ids"] = new JArray(t.party_ids),
            ["layers"] = new JArray(layers),
        };
        return root.ToString(Formatting.None);
    }
    #endregion

    #region 预测数据读取与建议
    public async Task FetchRecommendAsync(string? mapId = null)
    {
        try
        {
            var url = RecommendUrl + "?map=" + (mapId ?? "");
            if (!string.IsNullOrEmpty(DataVersion)) url += "&version=" + Uri.EscapeDataString(DataVersion);
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            req.Headers.Add("X-API-Key", Key());
            var resp = await Http.SendAsync(req);
            if (!resp.IsSuccessStatusCode) { Status = $"预测读取失败 {(int)resp.StatusCode}"; return; }
            var jo = JObject.Parse(await resp.Content.ReadAsStringAsync());
            if (jo["unchanged"]?.Value<bool>() == true) { Status = "预测数据无更新"; return; }
            Recommend = jo;
            DataVersion = jo["data_version"]?.ToString() ?? DataVersion;
            Status = "预测数据已同步";
        }
        catch (Exception ex) { Status = "预测读取异常: " + ex.Message; }
    }

    public record DoorStat(string Door, int Total, int Success, double Rate, double Wilson);

    /// <summary>当前层组合→各门统计；combo 缺失回退 overall_doors</summary>
    public List<DoorStat> GetDoorStats(string mapId, int layer, string? monster, List<(string name, int count)> specials)
    {
        var empty = new List<DoorStat>();
        var maps = Recommend?["maps"] as JObject;
        var m = maps?[mapId] as JObject;
        var ly = (m?["layers"] as JObject)?[layer.ToString()] as JObject;
        if (ly == null) return empty;

        JObject? doors = null;
        if (monster != null)
        {
            var norm = specials.OrderBy(s => s.name).Select(s => new JObject { ["name"] = s.name, ["count"] = s.count });
            var comboKey = monster + "|" + JsonConvert.SerializeObject(norm, Formatting.None);
            var combos = ly["combos"] as JObject;
            doors = (combos?[comboKey] as JObject)?["doors"] as JObject;
        }
        doors ??= ly["overall_doors"] as JObject;
        if (doors == null) return empty;

        var list = new List<DoorStat>();
        foreach (var p in doors.Properties())
        {
            var t = (int?)p.Value["total"] ?? 0;
            var s = (int?)p.Value["success"] ?? 0;
            if (t <= 0) continue;
            var rate = (double)s / t;
            list.Add(new DoorStat(p.Name, t, s, rate, Wilson(s, t)));
        }
        return list.OrderByDescending(d => d.Wilson).ThenByDescending(d => d.Total).ToList();
    }

    /// <summary>Wilson 置信下界（95%），防小样本误判</summary>
    private static double Wilson(int s, int n)
    {
        if (n == 0) return 0;
        double z = 1.96, p = (double)s / n;
        var denom = 1 + z * z / n;
        var centre = p + z * z / (2 * n);
        var spread = z * Math.Sqrt(p * (1 - p) / n + z * z / (4 * n * n));
        return (centre - spread) / denom;
    }
    #endregion

    public void Tick()
    {
        if (!UploadAllowed) return;
        if (_cfg.SiteConsentGiven && _cfg.SiteUploadEnabled && !Quarantined && _pending.Count > 0
            && (DateTime.Now - _lastSend).TotalSeconds > Math.Max(_retryAfter, 5))
            _ = FlushAsync();
    }
}
