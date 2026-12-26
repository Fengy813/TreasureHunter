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
/// 选门样本库 - 只记录选门图：挖宝者选的门(左/中/右) + 成败(聊天自动判定)
/// 本地持久化 + 可选线上聚合（所有使用者共享统计）
/// </summary>
public class SampleLib
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(8) };

    private readonly Configuration _cfg;
    private readonly IPluginLog _log;
    private DoorSample? _pending;
    private DateTime _lastUpload = DateTime.MinValue;

    public string Status { get; private set; } = "本地模式";
    public List<AggRow> Online { get; private set; } = new();
    public DateTime OnlineTime { get; private set; }

    public record AggRow(string Tier, int Door, int Succ, int Fail);

    public SampleLib(Configuration cfg, IPluginLog log)
    {
        _cfg = cfg;
        _log = log;
    }

    public DoorSample? Pending => _pending;

    /// <summary>记录一次选门（仅选门图层级）</summary>
    public void ChooseDoor(int door, string tier)
    {
        if (!TreasureData.IsDoorTier(tier)) return;
        if (_pending != null) Resolve(false);
        _pending = new DoorSample { Tier = tier, Door = door, Time = DateTime.Now };
    }

    /// <summary>聊天确认开门结果</summary>
    public void OnDoorResult(bool success)
    {
        if (_pending != null) Resolve(success);
    }

    /// <summary>副本结束仍未结算 → 失败</summary>
    public void OnDutyEnd()
    {
        if (_pending != null) Resolve(false);
    }

    private void Resolve(bool success)
    {
        var p = _pending!;
        p.Success = success;
        p.Resolved = true;
        _cfg.LocalSamples.Add(p);
        while (_cfg.LocalSamples.Count > TreasureData.SampleCap) _cfg.LocalSamples.RemoveAt(0);
        _pending = null;
    }

    public void Tick()
    {
        if (_pending != null && (DateTime.Now - _pending.Time).TotalSeconds > 20) Resolve(false);
        if (_cfg.SampleAutoUpload && !string.IsNullOrWhiteSpace(_cfg.SampleServerUrl)
            && (DateTime.Now - _lastUpload).TotalSeconds > 60)
            _ = UploadAsync();
    }

    /// <summary>本地统计：层×门 → 成功/失败</summary>
    public IEnumerable<(string tier, int door, int succ, int fail)> LocalStats() =>
        _cfg.LocalSamples.Where(s => s.Resolved)
            .GroupBy(s => (s.Tier, s.Door))
            .Select(g => (g.Key.Tier, g.Key.Door, g.Count(x => x.Success), g.Count(x => !x.Success)))
            .OrderBy(x => x.Tier).ThenBy(x => x.Door);

    /// <summary>上传未上传样本到线上样本库</summary>
    public async Task UploadAsync()
    {
        if (string.IsNullOrWhiteSpace(_cfg.SampleServerUrl)) { Status = "未配置线上地址"; return; }
        var batch = _cfg.LocalSamples.Where(s => s.Resolved && !s.Uploaded).Take(200).ToList();
        if (batch.Count == 0) { Status = "无待上传样本"; return; }
        try
        {
            var payload = JsonConvert.SerializeObject(new
            {
                userId = _cfg.SampleUserId,
                samples = batch.Select(s => new { tier = s.Tier, door = s.Door, success = s.Success })
            });
            var resp = await Http.PostAsync(_cfg.SampleServerUrl.TrimEnd('/') + "/submit",
                new StringContent(payload, Encoding.UTF8, "application/json"));
            if (resp.IsSuccessStatusCode)
            {
                foreach (var s in batch) s.Uploaded = true;
                _lastUpload = DateTime.Now;
                Status = $"已上传 {batch.Count} 条";
            }
            else Status = $"上传失败 {(int)resp.StatusCode}";
        }
        catch (Exception ex)
        {
            Status = "上传异常: " + ex.Message;
            _log.Debug($"SampleLib upload: {ex.Message}");
        }
    }

    /// <summary>拉取线上聚合统计</summary>
    public async Task FetchAsync()
    {
        if (string.IsNullOrWhiteSpace(_cfg.SampleServerUrl)) { Status = "未配置线上地址"; return; }
        try
        {
            var json = await Http.GetStringAsync(_cfg.SampleServerUrl.TrimEnd('/') + "/stats");
            var arr = JArray.Parse(json);
            Online = arr.Select(o => new AggRow(
                (string)o["tier"]!, (int)o["door"]!, (int)o["succ"]!, (int)o["fail"]!)).ToList();
            OnlineTime = DateTime.Now;
            Status = $"线上 {Online.Count} 组";
        }
        catch (Exception ex)
        {
            Status = "拉取异常: " + ex.Message;
            _log.Debug($"SampleLib fetch: {ex.Message}");
        }
    }
}