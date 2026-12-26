using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;
using Newtonsoft.Json.Linq;

namespace TreasureHunter;

/// <summary>
/// Universalis 市价服务 - 掉落估值自动化
/// 名称→物品ID 走 Lumina Excel；价格取 averagePrice（回退 minPrice），换算为万G
/// 结果写入配置 LivePrices（引用整体替换，读侧无锁安全）；失败回退手动单价
/// </summary>
public class PriceService
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(10) };

    private readonly IDataManager _data;
    private readonly IObjectTable _objects;
    private readonly IPluginLog _log;
    private readonly Configuration _cfg;

    private readonly ConcurrentDictionary<string, double> _prices = new();
    private readonly Dictionary<string, uint> _idCache = new();

    public string Status { get; private set; } = "未刷新";
    public DateTime LastUpdate { get; private set; }
    public bool Busy { get; private set; }

    public PriceService(IDataManager data, IObjectTable objects, IPluginLog log, Configuration cfg)
    {
        _data = data;
        _objects = objects;
        _log = log;
        _cfg = cfg;
    }

    /// <summary>服务器名：配置优先，否则取当前角色所在服</summary>
    public string World => string.IsNullOrWhiteSpace(_cfg.UniversalisWorld)
        ? (_objects.LocalPlayer?.CurrentWorld.ValueNullable?.Name.ToString() ?? "")
        : _cfg.UniversalisWorld.Trim();

    public bool TryGetPrice(string name, out double wan) => _prices.TryGetValue(name, out wan);

    /// <summary>后台刷新一组物品市价</summary>
    public async Task RefreshAsync(IEnumerable<string> names)
    {
        if (Busy) return;
        Busy = true;
        try
        {
            var world = World;
            if (string.IsNullOrEmpty(world))
            {
                Status = "无法识别服务器，请在设置中填写";
                return;
            }

            var sheet = _data.GetExcelSheet<Item>();
            if (sheet == null)
            {
                Status = "物品表不可用";
                return;
            }

            int ok = 0, fail = 0;
            foreach (var name in names.Distinct())
            {
                if (!_idCache.TryGetValue(name, out var id))
                {
                    var row = sheet.FirstOrDefault(r => r.Name.ToString() == name);
                    if (row.RowId == 0) { fail++; continue; }
                    id = row.RowId;
                    _idCache[name] = id;
                }

                try
                {
                    var json = await Http.GetStringAsync(
                        $"https://universalis.app/api/v2/{Uri.EscapeDataString(world)}/{id}");
                    var jo = JObject.Parse(json);
                    double avg = jo["averagePrice"]?.Value<double>() ?? 0;
                    if (avg <= 0) avg = jo["minPrice"]?.Value<double>() ?? 0;
                    if (avg > 0)
                    {
                        _prices[name] = avg / 10000.0;
                        ok++;
                    }
                    else fail++;
                }
                catch (Exception ex)
                {
                    fail++;
                    _log.Debug($"Universalis 查询 {name} 失败: {ex.Message}");
                }
            }

            // 整体替换发布，读侧迭代旧字典亦安全
            var published = new Dictionary<string, double>(_prices);
            _cfg.LivePrices = published;
            LastUpdate = DateTime.Now;
            Status = $"已更新 {ok} 项" + (fail > 0 ? $"，失败 {fail} 项" : "") + $"（{world}）";
        }
        catch (Exception ex)
        {
            Status = "刷新失败: " + ex.Message;
            _log.Warning($"Universalis 刷新异常: {ex.Message}");
        }
        finally
        {
            Busy = false;
        }
    }
}
