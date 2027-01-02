using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Dalamud.Plugin.Services;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace TreasureHunter;

/// <summary>
/// 宝库观测站开放API对接（schema v2 / X-API-Key 通道）
/// 密钥内嵌混淆存储，不在UI/日志明文展示；来源由密钥绑定，请求体不带 source
/// 本地队列/导出保存完整请求头+请求体信封，供离线核对与 curl 复跑
/// </summary>
public class SiteApi
{
    /// <summary>测试期硬锁：false=禁止任何上传（开关置灰），仅本地暂存/导出；解禁改true且需全面交叉验证</summary>
    public const bool UploadAllowed = false;

    private const string UploadUrl = "https://heikadi.top/FF14ds/WBKJ/deep/upload.php";
    private const string RecommendUrl = "https://heikadi.top/FF14ds/WBKJ/deep/recommend.php";
    private const string LayerUrl = "https://heikadi.top/FF14ds/WBKJ/deep/layer.php";

    // XOR(0x5A + i%7) 混淆后的密钥 blob（运行时解码，不落明文于UI/仓库）
    private const string ObfKey = "LDMDOD1uVD5vZGpvbQZsYjpvbWdSbjpkaTtnAms5ZDk8aFJsbGU7P2oBam89OzppUWlq";

    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };

    private readonly Configuration _cfg;
    private readonly IPluginLog _log;
    private readonly string _queuePath;
    private readonly string _cachePath;
    private readonly object _cacheLock = new();
    private readonly List<UploadEnvelope> _pending = new();
    private readonly object _pendingLock = new();
    private DateTime _lastSend = DateTime.MinValue;
    private int _retryAfter;
    private readonly System.Threading.SemaphoreSlim _flushGate = new(1, 1);

    public string Status { get; private set; } = "就绪";
    public string ConnectStatus { get; private set; } = "未测试";
    public bool Quarantined { get; private set; }
    public JObject? Recommend { get; private set; }
    public string DataVersion { get; private set; } = "";
    public int PendingCount { get { lock (_pendingLock) return _pending.Count; } }
    public IReadOnlyList<string> LastValidation { get; private set; } = new List<string>();

    /// <summary>完整请求信封（本地留存/导出用）</summary>
    [Serializable]
    public class UploadEnvelope
    {
        public string url = UploadUrl;
        public string method = "POST";
        public Dictionary<string, string> headers = new();
        public JObject body = new();
        public List<string> validation = new();
        public string created = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
    }

    public SiteApi(Configuration cfg, IPluginLog log, string configDir)
    {
        _cfg = cfg;
        _log = log;
        _queuePath = System.IO.Path.Combine(configDir, "pending_site_tasks.json");
        _cachePath = System.IO.Path.Combine(configDir, "recommend_cache.json");
        Load();
        LoadCache();
    }

    /// <summary>预测数据本地缓存：重载后直接可用，不必等手动同步</summary>
    private void LoadCache()
    {
        try
        {
            if (System.IO.File.Exists(_cachePath))
            {
                var jo = JObject.Parse(System.IO.File.ReadAllText(_cachePath));
                if (jo["maps"] is JObject) Recommend = jo;
            }
        }
        catch (Exception ex) { _log.Debug($"预测缓存读取失败: {ex.Message}"); }
    }

    private void SaveCache()
    {
        try
        {
            if (Recommend == null) return;
            lock (_cacheLock) System.IO.File.WriteAllText(_cachePath, Recommend.ToString(Formatting.None));
        }
        catch (Exception ex) { _log.Debug($"预测缓存保存失败: {ex.Message}"); }
    }

    private static string Key()
    {
        var b = Convert.FromBase64String(ObfKey);
        for (var i = 0; i < b.Length; i++) b[i] ^= (byte)(0x5A + i % 7);
        return Encoding.UTF8.GetString(b);
    }

    private static string SourceVersion =>
        typeof(SiteApi).Assembly.GetName().Version?.ToString() ?? "1.0.0";

    #region 队列（信封持久化）
    private void Load()
    {
        try
        {
            if (System.IO.File.Exists(_queuePath))
                lock (_pendingLock)
                    _pending.AddRange(JsonConvert.DeserializeObject<List<UploadEnvelope>>(
                        System.IO.File.ReadAllText(_queuePath)) ?? new());
        }
        catch (Exception ex) { _log.Debug($"待传队列读取失败: {ex.Message}"); }
    }

    private void Save()
    {
        try
        {
            string json;
            lock (_pendingLock) json = JsonConvert.SerializeObject(_pending, Formatting.Indented);
            System.IO.File.WriteAllText(_queuePath, json);
        }
        catch (Exception ex) { _log.Debug($"待传队列保存失败: {ex.Message}"); }
    }

    public void Enqueue(TreasureData.SiteTask t)
    {
        var env = BuildEnvelope(t);
        lock (_pendingLock) _pending.Add(env);
        Save();
        LastValidation = env.validation;
        if (!CanUpload(out var reason)) { Status = $"{reason}，仅本地暂存"; return; }
        if (env.validation.Count > 0) { Status = "校验未过，暂不上传: " + env.validation[0]; return; }
        if (_cfg.SiteUploadEnabled) _ = FlushAsync();
    }

    public void Clear()
    {
        lock (_pendingLock) _pending.Clear();
        Save();
    }

    public string ExportJson()
    {
        lock (_pendingLock) return JsonConvert.SerializeObject(_pending, Formatting.Indented);
    }
    #endregion

    #region 请求组装与规范校验
    /// <summary>组装完整请求信封（头+体），密钥仅存在于本地文件</summary>
    public UploadEnvelope BuildEnvelope(TreasureData.SiteTask t)
    {
        var body = BuildPayload(t);
        var env = new UploadEnvelope
        {
            headers = new Dictionary<string, string>
            {
                ["Content-Type"] = "application/json; charset=utf-8",
                ["X-API-Key"] = Key(),
                ["X-Source-Version"] = SourceVersion,
                ["User-Agent"] = $"TreasureHunter/{SourceVersion}",
            },
            body = JObject.Parse(body),
        };
        env.validation = Validate(env.body);
        return env;
    }

    /// <summary>对照 open-upload-api / vault 规范逐条校验</summary>
    public static List<string> Validate(JObject b)
    {
        var issues = new List<string>();
        if ((int?)b["schema"] != 2) issues.Add("schema 必须为 2");
        var mapId = b["map_id"]?.ToString() ?? "";
        var known = new Dictionary<string, (string mode, int doors)>
        {
            ["G8"] = ("door", 2), ["G10"] = ("door", 2), ["G10_DEEP"] = ("door", 3),
            ["G10_PLATE"] = ("plate", 0), ["G12"] = ("door", 2), ["G12_PLATE"] = ("plate", 0),
            ["G14"] = ("door", 2), ["G15"] = ("plate", 0), ["G17"] = ("door", 2), ["G18"] = ("plate", 0),
        };
        if (!known.TryGetValue(mapId, out var reg)) issues.Add("未知 map_id: " + mapId);
        else
        {
            if (b["mode"]?.ToString() != reg.mode) issues.Add("mode 与注册表不符");
            if ((int?)b["door_count"] != reg.doors) issues.Add("door_count 与注册表不符");
        }
        if (string.IsNullOrEmpty(b["start_time"]?.ToString())) issues.Add("缺 start_time");
        else if (!DateTimeOffset.TryParse(b["start_time"]!.ToString(), out _)) issues.Add("start_time 非 ISO8601");
        var layers = b["layers"] as JArray;
        if (layers == null || layers.Count == 0) issues.Add("无有效层");
        else if (layers.Count > 50) issues.Add("层数超过50");
        var party = b["party_ids"] as JArray;
        if (party != null)
        {
            if (party.Count > 8) issues.Add("party_ids 超过8");
            var seenParty = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var p in party)
            {
                var s = p.Type == JTokenType.String ? (p.Value<string>() ?? "") : "";
                if (!System.Text.RegularExpressions.Regex.IsMatch(s, "^[0-9A-Fa-f]{8}$"))
                {
                    issues.Add("party_ids 格式非法: " + p);
                    continue;
                }
                if (s == "00000000") issues.Add("party_ids 非法零ID");
                if (!seenParty.Add(s)) issues.Add("party_ids 重复: " + s);
            }
        }
        var endReason = b["end_reason"]?.ToString();
        var validReasons = new[] { "finish", "bottom", "leave", "interrupted", "deep_split", "plugin_unload" };
        if (!string.IsNullOrEmpty(endReason) && Array.IndexOf(validReasons, endReason) < 0)
            issues.Add("end_reason 非法: " + endReason);
        if (b["source"] != null) issues.Add("请求体不得带 source");
        foreach (var l in layers ?? new JArray())
        {
            var door = l["door"] as JObject;
            if (door != null)
            {
                var chosen = door["chosen"]?.ToString();
                var allow = reg.doors == 3 ? new[] { "左", "中", "右" } : new[] { "左", "右" };
                if (chosen != null && !allow.Contains(chosen)) issues.Add($"层{l["layer_num"]} door.chosen 非法: {chosen}");
                var res = door["result"]?.ToString();
                if (res != null && res != "success" && res != "fail" && res != "unknown") issues.Add("door.result 非法");
                if ((bool?)door["guaranteed"] != false) issues.Add("door.guaranteed 必须 false");
            }
            if (reg.mode == "plate" && l["door"] != null && l["door"]!.Type != JTokenType.Null) issues.Add("plate 图门字段须清空");
        }
        var size = Encoding.UTF8.GetByteCount(b.ToString(Formatting.None));
        if (size > 1024 * 1024) issues.Add("请求体超过1MB");
        return issues;
    }

    /// <summary>组装 schema v2 请求体（严格字段集）</summary>
    public string BuildPayload(TreasureData.SiteTask t)
    {
        var layers = t.layers.Where(l => l.cross_ok).Take(50).Select(l => new JObject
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
                    ["count"] = d != null && d.TryGetValue("count", out var c) ? Math.Max(1, Convert.ToInt32(c)) : 1,
                };
            })),
            ["items"] = new JArray(l.items),
            ["door"] = t.mode == "plate" || l.chosen_door == null ? null : new JObject
            {
                ["chosen"] = l.chosen_door,
                ["result"] = l.success switch
                {
                    TreasureData.DoorResult.Success => "success",
                    TreasureData.DoorResult.Fail => "fail",
                    _ => "unknown",
                },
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
            ["party_ids"] = new JArray(TreasureData.NormalizePartyIds(t.party_ids)),
            ["layers"] = new JArray(layers),
        };
        return root.ToString(Formatting.None);
    }
    #endregion

    /// <summary>上传前置检查：硬锁/交叉验证/知情同意/隔离状态</summary>
    private bool CanUpload(out string reason)
    {
        if (!UploadAllowed || !_cfg.CrossValidateFull) { reason = "未开启全面交叉验证"; return false; }
        if (!_cfg.SiteConsentGiven) { reason = "未同意贡献"; return false; }
        if (Quarantined) { reason = "来源被隔离"; return false; }
        reason = "";
        return true;
    }

    #region 上传
    public async Task FlushAsync()
    {
        if (!CanUpload(out var reason)) { Status = $"{reason}，停止上传"; return; }
        // 防重入：已有刷新在跑则本次直接返回，避免并发操作 _pending 造成重复发送/越界
        if (!await _flushGate.WaitAsync(0)) return;
        try
        {
            while (true)
            {
                UploadEnvelope? env;
                lock (_pendingLock) { env = _pending.Count > 0 ? _pending[0] : null; }
                if (env == null) break;

                var wait = Math.Max(_retryAfter, 1) - (int)(DateTime.Now - _lastSend).TotalSeconds;
                if (wait > 0) await Task.Delay(wait * 1000);
                _retryAfter = 0;
                _lastSend = DateTime.Now;

                if (env.validation.Count > 0) { Status = "队首校验未过: " + env.validation[0]; return; }
                try
                {
                    using var req = new HttpRequestMessage(HttpMethod.Post, env.url)
                    {
                        Content = new StringContent(env.body.ToString(Formatting.None), Encoding.UTF8, "application/json"),
                    };
                    foreach (var h in env.headers)
                        if (h.Key != "Content-Type") req.Headers.TryAddWithoutValidation(h.Key, h.Value);
                    var resp = await Http.SendAsync(req);
                    var body = await resp.Content.ReadAsStringAsync();
                    var jo = TryParse(body);
                    var status = jo?["status"]?.ToString() ?? "";

                    if (resp.IsSuccessStatusCode && (status == "success" || status == "merged"))
                    {
                        int remaining;
                        lock (_pendingLock) { _pending.RemoveAt(0); remaining = _pending.Count; }
                        Save();
                        Status = status == "merged" ? "已按层合并" : $"上传成功（余 {remaining}）";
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
            int cnt; lock (_pendingLock) cnt = _pending.Count;
            Status = cnt == 0 ? "队列已清空" : Status;
        }
        finally
        {
            _flushGate.Release();
        }
    }

    private static JObject? TryParse(string s)
    {
        try { return JObject.Parse(s); } catch { return null; }
    }
    #endregion

    #region 连通性测试与预测读取
    /// <summary>只读连通性测试（不受上传硬锁影响）</summary>
    public async Task TestConnectAsync()
    {
        var sw = Stopwatch.StartNew();
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, RecommendUrl + "?map=G10");
            req.Headers.Add("X-API-Key", Key());
            var resp = await Http.SendAsync(req);
            sw.Stop();
            ConnectStatus = $"HTTP {(int)resp.StatusCode}　{sw.ElapsedMilliseconds}ms　" +
                ((int)resp.StatusCode == 200 ? "通道通畅" :
                 (int)resp.StatusCode == 403 ? "密钥被拒/来源隔离" : "异常状态");
        }
        catch (Exception ex)
        {
            sw.Stop();
            ConnectStatus = "连接失败: " + ex.Message;
        }
    }

    public async Task FetchRecommendAsync(string? mapId = null)
    {
        try
        {
            var url = RecommendUrl + "?map=" + (mapId ?? "");
            if (!string.IsNullOrEmpty(DataVersion)) url += "&version=" + Uri.EscapeDataString(DataVersion);
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            req.Headers.Add("X-API-Key", Key());
            var resp = await Http.SendAsync(req);
            if (!resp.IsSuccessStatusCode)
            {
                // 密钥被拒/来源隔离：回退到公开 layer.php 页面解析样本库
                if (mapId != null)
                {
                    await FetchPublicFallbackAsync(mapId);
                    return;
                }
                Status = $"预测读取失败 {(int)resp.StatusCode}";
                return;
            }
            var jo = JObject.Parse(await resp.Content.ReadAsStringAsync());
            if (jo["unchanged"]?.Value<bool>() == true) { Status = "预测数据无更新"; return; }
            Recommend = jo;
            DataVersion = jo["data_version"]?.ToString() ?? DataVersion;
            SaveCache();
            Status = "预测数据已同步";
        }
        catch (Exception ex) { Status = "预测读取异常: " + ex.Message; }
    }

    /// <summary>公开页面回退：按层抓取 layer.php 解析各门总体样本（无需密钥）</summary>
    private async Task FetchPublicFallbackAsync(string mapId)
    {
        try
        {
            EnsureRecommendShell();
            for (int layer = 1; layer <= 7; layer++)
            {
                var url = $"{LayerUrl}?map={mapId}&layer={layer}";
                var resp = await Http.GetAsync(url);
                if (!resp.IsSuccessStatusCode) break; // 该层不存在，停止
                var html = await resp.Content.ReadAsStringAsync();
                var parsed = ParseLayerHtml(html);
                if (parsed == null) continue;
                var maps = Recommend!["maps"] as JObject;
                var m = maps![mapId] as JObject ?? new JObject();
                var layers = m["layers"] as JObject ?? new JObject();
                layers[layer.ToString()] = parsed;
                m["layers"] = layers;
                maps[mapId] = m;
            }
            SaveCache();
            Status = "预测数据已同步（公开页面回退）";
        }
        catch (Exception ex) { Status = "公开页面回退异常: " + ex.Message; }
    }

    /// <summary>确保 Recommend 有 maps 空壳（供回退填充）</summary>
    private void EnsureRecommendShell()
    {
        Recommend ??= new JObject { ["maps"] = new JObject(), ["allowed_specials"] = new JArray() };
        Recommend["maps"] ??= new JObject();
    }

    /// <summary>解析 layer.php 各门总体样本：左门/中门/右门 → {n, wins}（overall_doors 结构）</summary>
    private static JObject? ParseLayerOverall(string html)
    {
        try
        {
            var text = Regex.Replace(html, @"<(script|style)[^>]*>.*?</\1>", " ", RegexOptions.Singleline | RegexOptions.IgnoreCase);
            text = Regex.Replace(text, @"<[^>]+>", " ");
            text = WebUtility.HtmlDecode(text);

            var doors = new JObject();
            var doorRx = new Regex(@"(左门|中门|右门)");
            var attemptRx = new Regex(@"尝试\s*([\d,]+)\s*成功\s*([\d,]+)");
            foreach (Match dm in doorRx.Matches(text))
            {
                var key = dm.Groups[1].Value switch { "左门" => "左", "中门" => "中", "右门" => "右", _ => "" };
                if (key == "") continue;
                var am = attemptRx.Match(text, dm.Index + dm.Length);
                if (!am.Success) continue;
                var n = int.Parse(am.Groups[1].Value.Replace(",", ""));
                var wins = int.Parse(am.Groups[2].Value.Replace(",", ""));
                doors[key] = new JObject { ["n"] = n, ["wins"] = wins };
            }
            return doors.Count > 0 ? new JObject { ["overall_doors"] = doors } : null;
        }
        catch { return null; }
    }

    /// <summary>解析 layer.php：同时返回 overall_doors 与 combos（怪物组合 → 各门）</summary>
    private static JObject? ParseLayerHtml(string html)
    {
        var overall = ParseLayerOverall(html);
        var combos = ParseLayerCombos(html);
        if (overall == null && combos == null) return null;
        var result = new JObject();
        if (overall != null && overall["overall_doors"] != null) result["overall_doors"] = overall["overall_doors"];
        if (combos != null) result["combos"] = combos;
        return result;
    }

    /// <summary>解析 layer.php 怪物组合细分：组合名 → 各门 {n, wins}（combos 结构，与 recommend.php 同构）</summary>
    private static JObject? ParseLayerCombos(string html)
    {
        try
        {
            var text = Regex.Replace(html, @"<(script|style)[^>]*>.*?</\1>", "\n", RegexOptions.Singleline | RegexOptions.IgnoreCase);
            text = Regex.Replace(text, @"<br\s*/?>", "\n", RegexOptions.IgnoreCase);
            text = Regex.Replace(text, @"</(?:p|div|h[1-6]|li|tr)>", "\n", RegexOptions.IgnoreCase);
            text = Regex.Replace(text, @"<[^>]+>", "");
            text = WebUtility.HtmlDecode(text);

            var combos = new JObject();
            var doorRx = new Regex(@"(左门|中门|右门)");
            var comboRx = new Regex(@"([^\n]+?)\s*\n\s*n=(\d+)\s*成功\s*(\d+)");

            var doorMatches = doorRx.Matches(text);
            var comboMatches = comboRx.Matches(text);
            int doorIdx = 0;
            string currentDoor = "";
            foreach (Match cm in comboMatches)
            {
                while (doorIdx < doorMatches.Count && doorMatches[doorIdx].Index < cm.Index)
                {
                    currentDoor = doorMatches[doorIdx].Groups[1].Value switch { "左门" => "左", "中门" => "中", "右门" => "右", _ => "" };
                    doorIdx++;
                }
                if (currentDoor == "") continue;

                var comboName = cm.Groups[1].Value.Trim();
                int n = int.Parse(cm.Groups[2].Value);
                int wins = int.Parse(cm.Groups[3].Value);
                var (monster, specials) = SplitCombo(comboName);
                if (string.IsNullOrEmpty(monster) || monster == "未知") continue; // 跳过"未知"（无代表怪）
                var comboKey = BuildComboKey(monster, specials);

                var comboObj = combos[comboKey] as JObject ?? new JObject();
                var doors = comboObj["doors"] as JObject ?? new JObject();
                doors[currentDoor] = new JObject { ["n"] = n, ["wins"] = wins };
                comboObj["doors"] = doors;
                combos[comboKey] = comboObj;
            }
            return combos.Count > 0 ? combos : null;
        }
        catch { return null; }
    }

    /// <summary>拆分组合名 "怪物+特殊怪1+特殊怪2..." → (monster, specials 含数量)</summary>
    private static (string monster, List<(string name, int count)> specials) SplitCombo(string comboName)
    {
        var parts = comboName.Split('+');
        var monster = parts.Length > 0 ? parts[0].Trim() : "";
        var dict = new Dictionary<string, int>();
        for (int i = 1; i < parts.Length; i++)
        {
            var s = parts[i].Trim();
            if (string.IsNullOrEmpty(s)) continue;
            dict.TryGetValue(s, out var c);
            dict[s] = c + 1;
        }
        return (monster, dict.Select(kv => (kv.Key, kv.Value)).ToList());
    }

    /// <summary>构造 comboKey：无特殊怪=monster；有特殊怪=monster|specialsJson（与 recommend.php 查询键一致）</summary>
    private static string BuildComboKey(string monster, List<(string name, int count)> specials)
    {
        if (specials.Count == 0) return monster;
        var norm = specials.OrderBy(s => s.name).Select(s => new JObject { ["name"] = s.name, ["count"] = s.count });
        return monster + "|" + JsonConvert.SerializeObject(norm, Formatting.None);
    }

    public record DoorStat(string Door, int Total, int Success, double Rate, double Wilson);

    /// <summary>站点下发的特殊怪白名单（全地图通用，动态补充内置表）</summary>
    public List<string> GetAllowedSpecials(string? mapId)
    {
        var res = new List<string>();
        var node = Recommend?["allowed_specials"];
        if (node is JArray arr)
            foreach (var x in arr) res.Add(x.ToString());
        else if (node is JObject obj && mapId != null && obj[mapId] is JArray ma)
            foreach (var x in ma) res.Add(x.ToString());
        return res;
    }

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
            doors = (combos?[comboKey] as JObject)?["doors"] as JObject
                    ?? (combos?[monster] as JObject)?["doors"] as JObject;
        }
        doors ??= ly["overall_doors"] as JObject;
        if (doors == null) return empty;

        var list = new List<DoorStat>();
        foreach (var p in doors.Properties())
        {
            var t = (int?)p.Value["n"] ?? (int?)p.Value["total"] ?? 0;
            var s = (int?)p.Value["wins"] ?? (int?)p.Value["success"] ?? 0;
            if (t <= 0) continue;
            var rate = (double)s / t;
            list.Add(new DoorStat(p.Name, t, s, rate, Wilson(s, t)));
        }
        return list.OrderByDescending(d => d.Wilson).ThenByDescending(d => d.Total).ToList();
    }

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
        if (!CanUpload(out _)) return;
        int pc; lock (_pendingLock) pc = _pending.Count;
        if (_cfg.SiteUploadEnabled && pc > 0
            && (DateTime.Now - _lastSend).TotalSeconds > Math.Max(_retryAfter, 5))
            _ = FlushAsync();
    }
}
