using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using Dalamud.Plugin.Services;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace TreasureHunter;

/// <summary>
/// 宝库观测站对接 - 协议对齐 deep_data_collector（upload.php / sync.php + X-Auth-Key）
/// 上传为人工辅助模式：选门由玩家点选，成败由聊天自动判定；monster 留空（不参与怪物组合推荐）
/// </summary>
public class SiteBridge
{
    private const string UploadUrl = "https://heikadi.top/FF14ds/WBKJ/deep/upload.php";
    private const string SyncUrl = "https://heikadi.top/FF14ds/WBKJ/deep/sync.php";

    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(12) };

    private readonly Configuration _cfg;
    private readonly IPluginLog _log;
    private readonly string _queuePath;
    private readonly string _configDir;
    private List<TreasureData.SiteTask> _pending = new();
    private DateTime _lastSync = DateTime.MinValue;

    public string Status { get; private set; } = "未启用";
    public JObject? Stats { get; private set; }

    public SiteBridge(Configuration cfg, IPluginLog log, string configDir)
    {
        _cfg = cfg;
        _log = log;
        _configDir = configDir;
        _queuePath = Path.Combine(configDir, "pending_site_uploads.json");
        LoadQueue();
    }

    /// <summary>内置 keygen 自动释放到配置目录（可被自定义路径覆盖）</summary>
    private string? EnsureKeygen()
    {
        try
        {
            var dst = Path.Combine(_configDir, "keygen.exe");
            if (!File.Exists(dst))
            {
                using var src = typeof(SiteBridge).Assembly.GetManifestResourceStream("TreasureHunter.Assets.keygen.exe");
                if (src == null) return null;
                using var fs = File.Create(dst);
                src.CopyTo(fs);
            }
            return dst;
        }
        catch (Exception ex)
        {
            _log.Debug($"keygen 释放失败: {ex.Message}");
            return null;
        }
    }

    /// <summary>调用 keygen.exe 获取机器绑定密钥</summary>
    public string? GetKey()
    {
        try
        {
            var path = string.IsNullOrWhiteSpace(_cfg.SiteKeygenPath) ? EnsureKeygen() : _cfg.SiteKeygenPath;
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return null;
            var psi = new ProcessStartInfo
            {
                FileName = path,
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            using var p = Process.Start(psi);
            if (p == null) return null;
            var keyOut = p.StandardOutput.ReadToEnd().Trim();
            p.WaitForExit(5000);
            return string.IsNullOrEmpty(keyOut) ? null : keyOut;
        }
        catch (Exception ex)
        {
            _log.Debug($"keygen 失败: {ex.Message}");
            return null;
        }
    }

    /// <summary>拉取全站统计（供观测站页展示）</summary>
    public async Task SyncAsync()
    {
        var key = GetKey();
        if (key == null) { Status = "未配置 keygen 路径"; return; }
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, SyncUrl);
            req.Headers.Add("X-Auth-Key", key);
            var resp = await Http.SendAsync(req);
            if (!resp.IsSuccessStatusCode) { Status = $"同步失败 {(int)resp.StatusCode}"; return; }
            var json = await resp.Content.ReadAsStringAsync();
            Stats = JObject.Parse(json);
            _lastSync = DateTime.Now;
            Status = $"已同步 {_lastSync:HH:mm:ss}";
        }
        catch (Exception ex) { Status = "同步异常: " + ex.Message; }
    }

    /// <summary>入队并异步上传（失败留存重试）</summary>
    public void EnqueueUpload(TreasureData.SiteTask task)
    {
        if (!_cfg.SiteUploadEnabled) return;
        _pending.Add(task);
        SaveQueue();
        _ = FlushAsync();
    }

    public async Task FlushAsync()
    {
        var key = GetKey();
        if (key == null) { Status = "未配置 keygen 路径，暂存待传"; return; }
        var batch = new List<TreasureData.SiteTask>(_pending);
        foreach (var task in batch)
        {
            try
            {
                var payload = JsonConvert.SerializeObject(task);
                using var req = new HttpRequestMessage(HttpMethod.Post, UploadUrl)
                {
                    Content = new StringContent(payload, Encoding.UTF8, "application/json"),
                };
                req.Headers.Add("X-Auth-Key", key);
                var resp = await Http.SendAsync(req);
                if (resp.IsSuccessStatusCode)
                {
                    _pending.Remove(task);
                    Status = $"已上传 {_pending.Count} 待传";
                }
                else
                {
                    Status = $"上传被拒 {(int)resp.StatusCode}";
                    break;
                }
            }
            catch (Exception ex)
            {
                Status = "上传异常: " + ex.Message;
                break;
            }
        }
        SaveQueue();
    }

    public void Tick()
    {
        if (_pending.Count > 0 && (DateTime.Now - _lastSync).TotalSeconds > 60)
        {
            _lastSync = DateTime.Now;
            _ = FlushAsync();
        }
    }

    private void LoadQueue()
    {
        try
        {
            if (File.Exists(_queuePath))
                _pending = JsonConvert.DeserializeObject<List<TreasureData.SiteTask>>(File.ReadAllText(_queuePath)) ?? new();
        }
        catch { _pending = new(); }
    }

    private void SaveQueue()
    {
        try { File.WriteAllText(_queuePath, JsonConvert.SerializeObject(_pending)); }
        catch (Exception ex) { _log.Debug($"队列保存失败: {ex.Message}"); }
    }
}
