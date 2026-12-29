using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.Command;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace TreasureHunter;

/// <summary>
/// 挖宝会计 - Dalamud 卫月插件主入口
/// 
/// 监听聊天日志自动统计挖宝数据，计算盈亏，支持分段结算、报表导出与小队发送。
/// </summary>
public sealed class Plugin : IDalamudPlugin
{
    public string Name => "挖宝会计";

    private const string CommandName = "/treasure";
    private const string ShortCommandName = "/th";

    private readonly IDalamudPluginInterface _pluginInterface;
    private readonly ICommandManager _commandManager;
    private readonly IChatGui _chatGui;
    private readonly IClientState _clientState;
    private readonly IPluginLog _log;

    private readonly WindowSystem _windowSystem;

    // 鲶鱼精邮差桥接
    private readonly PostNamazuBridge _bridge;

    // Universalis 市价服务
    private readonly PriceService _prices;

    private static readonly Random _diceRng = new();
    private readonly ConcurrentQueue<string> _partyFallback = new();
    private readonly ConcurrentQueue<string> _nativeQueue = new();
    private readonly IObjectTable _objectTable;
    private readonly ITargetManager _targetManager;
    private readonly IPartyList _partyList;
    private readonly IGameGui _gameGui;
    private readonly IDataManager _dataManager;
    private readonly Dalamud.Plugin.Services.ICondition _condition;
    private readonly SiteApi _api;
    private readonly PacketObserver _observer;
    private readonly MonsterDetector _monsterDetector;
    private readonly TreasurePredictor _predictor;
    private readonly FloorDetector _floorDetector;
    private DateTime _lastRec = DateTime.MinValue;
    private DateTime _lastChannelWarn = DateTime.MinValue;
    private HashSet<ulong> _prevDoorIds = new();
    private string? _lastWlMap;
    private Dictionary<ulong, uint> _prevNpcIds = new();
    private Dictionary<ulong, string> _prevAll = new();
    private long _lastGil = -1;
    private DateTime _lastGilPoll = DateTime.MinValue;
    private uint _lastHoverItem;
    private DateTime _lastHoverAt = DateTime.MinValue;
    private readonly Dictionary<uint, string> _itemNameCache = new();
    private DateTime _lastDoorAdviceAt = DateTime.MinValue;
    private string? _lastWheelSummon;
    private DateTime _lastWheelAt = DateTime.MinValue;

    // 贴图（嵌入资源）
    private readonly ISharedImmediateTexture _ballTexture;
    private readonly ISharedImmediateTexture _iconTexture;

    // 核心组件
    private Configuration _config = null!;
    private TreasureData _data = null!;
    private LogParser _logParser = null!;
    private MainWindow _mainWindow = null!;
    private SettingsWindow _settingsWindow = null!;
    private FloatBallWindow _floatBall = null!;

    // 配置文件路径（按账号区分 / 全账号同步）
    private string _configPath;
    private readonly string _contentId;
    private readonly string _globalPath;

    public Plugin(
        IDalamudPluginInterface pluginInterface,
        ICommandManager commandManager,
        IChatGui chatGui,
        IClientState clientState,
        IPlayerState playerState,
        IPluginLog log,
        IDataManager dataManager,
        IObjectTable objectTable,
        ITargetManager targetManager,
        IPartyList partyList,
        IGameGui gameGui,
        Dalamud.Plugin.Services.ICondition condition,
        IGameInteropProvider gameInteropProvider,
        ISigScanner sigScanner,
        ITextureProvider textureProvider)
    {
        _pluginInterface = pluginInterface;
        _commandManager = commandManager;
        _chatGui = chatGui;
        _clientState = clientState;
        _log = log;
        _objectTable = objectTable;
        _targetManager = targetManager;
        _partyList = partyList;
        _gameGui = gameGui;
        _dataManager = dataManager;
        _condition = condition;

        // 从嵌入资源加载贴图（悬浮球 + 窗口图标）
        var asm = typeof(Plugin).Assembly;
        _ballTexture = textureProvider.GetFromManifestResource(asm, "TreasureHunter.Assets.ball.png");
        _iconTexture = textureProvider.GetFromManifestResource(asm, "TreasureHunter.Assets.icon.png");

        // 账号识别码 + 配置路径（按账号区分 / 全账号同步）
        _contentId = playerState.ContentId.ToString("X16");
        _globalPath = Path.Combine(_pluginInterface.ConfigDirectory.FullName, "treasureHunter_global.json");
        _configPath = ResolveConfigPath(LoadGlobalSyncFlag());

        // 加载配置
        _config = LoadConfig();

        // 市价服务
        _prices = new PriceService(dataManager, objectTable, log, _config);

        // 鲶鱼精邮差桥接（IPC探测 + HTTP回退）
        _bridge = new PostNamazuBridge(pluginInterface, _config, log);

        // 初始化数据
        _data = new TreasureData();
        // 逐层战利品只记录设置中勾选的特殊掉落物（ItemPrices 中有且 ItemSpecial 未取消勾选）
        _data.ItemFilter = name => _config.ItemPrices.ContainsKey(name) && _config.IsSpecial(name);
        LoadSession();
        _api = new SiteApi(_config, log, _pluginInterface.ConfigDirectory.FullName);
        _observer = new PacketObserver(_config, log, _pluginInterface.ConfigDirectory.FullName);
        _monsterDetector = new MonsterDetector(
            objectTable, sigScanner, log,
            _pluginInterface.ConfigDirectory.FullName);
        if (_config.SiteAutoRecord)
            _monsterDetector.Enable(_config.CalibCapture);

        // 层号检测器（Hook ShowLogMessageUInt）
        _floorDetector = new FloorDetector(sigScanner, log, _pluginInterface.ConfigDirectory.FullName);
        _floorDetector.Enable();

        // 宝藏库实时预测（转盘召唤 / 开门结果）
        _predictor = new TreasurePredictor(gameInteropProvider, log);
        _predictor.OnWheel += (map, summon) =>
        {
            // 去重：同一召唤结果 3 秒内只处理一次（网络包可能重复）
            var now = DateTime.Now;
            if (summon == _lastWheelSummon && (now - _lastWheelAt).TotalSeconds < 3) return;
            _lastWheelSummon = summon;
            _lastWheelAt = now;
            _data.SiteSetSummon(summon);
            // 转盘结束 = 当前层完成 → 状态机换层（不依赖聊天关键词）
            if (summon == "转盘结束")
                _data.SitePlateAdvance();
            if (_config.ForecastDisplayEnabled)
                SendForecast($"[挖宝会计] 转盘预测: {map} → {summon}");
        };
        _predictor.OnGate += (round, ok) =>
        {
            _data.SiteSetGateForecast(ok);
            if (_config.ForecastDisplayEnabled)
                SendForecast($"[挖宝会计] 开门预测: 第{round}轮 {(ok ? "成功" : "失败")}");
        };

        // 初始化窗口系统
        _windowSystem = new WindowSystem("TreasureHunter");

        // 创建窗口
        _mainWindow = new MainWindow(this, _config, _data, _iconTexture, textureProvider, pluginInterface.UiBuilder);
        _settingsWindow = new SettingsWindow(this, _config, textureProvider, _iconTexture, _prices);
        _floatBall = new FloatBallWindow(_data, _config, () =>
        {
            // 点击悬浮球 → 展开主面板，隐藏悬浮球
            ExpandFromBall();
        }, _ballTexture, textureProvider, n => RollDiceAndSend(n));

        _windowSystem.AddWindow(_mainWindow);
        _windowSystem.AddWindow(_settingsWindow);
        _windowSystem.AddWindow(_floatBall);

        // 每次开游戏默认窗口全关；悬浮球始终显示，停留在最后记录位置
        _settingsWindow.IsOpen = false;
        _mainWindow.IsOpen = false;
        _floatBall.IsOpen = true;

        // 初始化日志解析器
        _logParser = new LogParser(_chatGui, _config, _data);

        // 绑定日志解析事件（默语/提醒行为）
        _logParser.Echo += msg => _chatGui.Print($"[挖宝会计] {msg}");
        _logParser.ResetDone += () => _chatGui.Print("[挖宝会计] 已重置");
        _logParser.ResetRequested += RequestReset;
        _logParser.DiceRequested += n => RollDiceAndSend(n);
        _logParser.SiteTaskCompleted += EnqueueSiteTask;
        _logParser.DoorOpened += () =>
        {
            var p = _objectTable.LocalPlayer;
            if (p != null) _data.SiteDoorOpened(p.Position.X, p.Position.Y, p.Position.Z);
        };
        _logParser.CofferOpened += () =>
        {
            _data.SiteCoffer();
            // 宝箱打开 = 当前层成功 → 推送下一层的全站样本预测
            PushNextLayerForecast();
        };
        _logParser.DutyEnd += summary => SendReminder(_config.DutyEndChannel,
            _config.DutyEndText.Replace("{maps}", _data.MapNum.ToString())
                .Replace("{green}", _data.GreenMapNum.ToString())
                .Replace("{portals}", _data.PortalNum.ToString())
                .Replace("{bottoms}", _data.BottomNum.ToString()));
        _logParser.DoorGlow += door => SendReminder(_config.DoorGlowChannel, _config.DoorGlowText.Replace("{door}", door));
        _logParser.RollReminder += () => SendReminder(_config.RollChannel, _config.RollText);
        _logParser.Query += SendReport;

        // 换层时全量快照当前在场怪物（跳过已见过的旧层怪），确保新层存量怪不遗漏
        _data.LayerChanged += () => FullSnapshotMonsters(false);

        // 注册命令
        _commandManager.AddHandler(CommandName, new CommandInfo(OnCommand)
        {
            HelpMessage = "挖宝会计插件。用法: /treasure [show|settings|split|send|reset|help]",
            ShowInHelp = true
        });
        _commandManager.AddHandler(ShortCommandName, new CommandInfo(OnCommand)
        {
            HelpMessage = "/treasure 的快捷命令",
            ShowInHelp = true
        });

        // UI 绘制
        _pluginInterface.UiBuilder.Draw += DrawUI;
        _pluginInterface.UiBuilder.OpenConfigUi += OpenConfigUI;

        _log.Info("挖宝会计插件已加载！使用 /treasure 或 /th 命令。");
        _chatGui.Print("[挖宝会计] 插件已加载！使用 /treasure 打开主窗口。");
    }

    #region 配置管理

    /// <summary>读取全账号同步开关（存全局文件，跨账号共享）</summary>
    private bool LoadGlobalSyncFlag()
    {
        try
        {
            if (File.Exists(_globalPath))
            {
                var jo = JObject.Parse(File.ReadAllText(_globalPath));
                return jo["SyncAllAccounts"]?.Value<bool>() ?? false;
            }
        }
        catch { }
        return false;
    }

    private void SaveGlobalSyncFlag(bool sync)
    {
        try
        {
            File.WriteAllText(_globalPath, JsonConvert.SerializeObject(new { SyncAllAccounts = sync }, Formatting.Indented), Encoding.UTF8);
        }
        catch { }
    }

    /// <summary>按账号开关解析配置路径：同步=全局文件；区分=账号文件</summary>
    private string ResolveConfigPath(bool sync)
    {
        var dir = _pluginInterface.ConfigDirectory.FullName;
        return sync
            ? Path.Combine(dir, "treasureHunter.json")
            : Path.Combine(dir, $"treasureHunter_{_contentId}.json");
    }

    private Configuration LoadConfig()
    {
        try
        {
            if (File.Exists(_configPath))
            {
                var json = File.ReadAllText(_configPath);
                var config = JsonConvert.DeserializeObject<Configuration>(json);
                if (config == null) return new Configuration();
                if (config.Version < 2)
                {
                    // v2 迁移：物品表重置为新默认（按地图版本分组）
                    var fresh = new Configuration();
                    config.ItemPrices = fresh.ItemPrices;
                    config.ItemBonusWage = fresh.ItemBonusWage;
                    config.ItemTiers = fresh.ItemTiers;
                    config.PriceLocked = new Dictionary<string, bool>();
                    config.Version = 2;
                }
                if (config.Theme > 2) config.Theme = 0; // 旧主题迁移到主题1
                // 提示默认文本追加音效 <se.6>：仅当仍为旧默认值（用户未自定义）时更新
                var freshText = new Configuration();
                if (config.RollText == "roll一下点/捡皮袋/宝箱!" || config.RollText == "roll一下点/捡皮袋/宝箱!<1><2><3>")
                    config.RollText = freshText.RollText;
                if (config.DoorGlowText == "{door}{door}{door}！！" || config.DoorGlowText == "{door}{door}{door}！！<1><2><3>")
                    config.DoorGlowText = freshText.DoorGlowText;
                if (config.DutyEndText == "完成地图数: {maps}　绿图: {green}　洞: {portals}　底: {bottoms}"
                    || config.DutyEndText == "完成地图数: {maps}　绿图: {green}　洞: {portals}　底: {bottoms}<1><2><3>")
                    config.DutyEndText = freshText.DutyEndText;
                if (config.DicePartyText == "选门骰子({choices}选1): {result}" || config.DicePartyText == "选门骰子({choices}选1): {result}<1><2><3>")
                    config.DicePartyText = freshText.DicePartyText;
                config.SiteUploadEnabled = false; // 测试期硬锁上传
                config.SyncAllAccounts = LoadGlobalSyncFlag();
                return config;
            }
        }
        catch (Exception ex)
        {
            _log.Error($"加载配置失败: {ex.Message}");
        }
        return new Configuration();
    }

    public void SaveConfig()
    {
        try
        {
            // 按开关重新解析路径，并保存全局开关
            _configPath = ResolveConfigPath(_config.SyncAllAccounts);
            SaveGlobalSyncFlag(_config.SyncAllAccounts);

            var dir = Path.GetDirectoryName(_configPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            var json = JsonConvert.SerializeObject(_config, Formatting.Indented);
            File.WriteAllText(_configPath, json, Encoding.UTF8);

            _chatGui.Print("[挖宝会计] 设置已保存。");
            _log.Info("配置已保存");
        }
        catch (Exception ex)
        {
            _log.Error($"保存配置失败: {ex.Message}");
            _chatGui.Print($"[挖宝会计] 保存设置失败: {ex.Message}");
        }
    }

    #endregion

    #region 命令处理

    private void OnCommand(string command, string args)
    {
        args = args.Trim().ToLower();

        switch (args)
        {
            case "":
            case "show":
                ToggleMainWindow();
                break;

            case "settings":
            case "config":
                ToggleSettings();
                break;

            case "split":
                SplitSession();
                break;

            case "send":
                SendResult();
                break;

            case "reset":
                ResetSession();
                break;

            case "help":
            case "h":
                PrintHelp();
                break;

            default:
                _chatGui.Print($"[挖宝会计] 未知命令: {args}。输入 /treasure help 查看帮助。");
                break;
        }
    }

    private void PrintHelp()
    {
        var help = new StringBuilder();
        help.AppendLine("═══ 挖宝会计 帮助 ═══");
        help.AppendLine("/treasure           → 显示/隐藏主窗口");
        help.AppendLine("/treasure settings  → 打开设置窗口");
        help.AppendLine("/treasure split     → 分段结算（保存当前进度）");
        help.AppendLine("/treasure send      → 生成报表（默语+复制到剪贴板）");
        help.AppendLine("/treasure reset     → 重置当前段数据");
        help.AppendLine("/treasure help      → 显示此帮助");
        help.AppendLine("/th                 → /treasure 的快捷命令");
        help.AppendLine("默语命令: 挖宝重置 / 地图+N / 地图N / 招募内容：xxx / 挖宝查询");

        _chatGui.Print(help.ToString());
    }

    #endregion

    #region 核心操作

    /// <summary>
    /// 切换主窗口和悬浮球（二者互斥）
    /// </summary>
    public void ToggleMainWindow()
    {
        if (_mainWindow.IsOpen)
            CollapseToBall();
        else
            ExpandFromBall();
    }

    /// <summary>
    /// 折叠主面板为悬浮球
    /// </summary>
    public void CollapseToBall()
    {
        _mainWindow.IsOpen = false;
        _floatBall.IsOpen = true;
        _config.MainWindowVisible = false;
    }

    /// <summary>
    /// 从悬浮球展开主面板
    /// </summary>
    public void ExpandFromBall()
    {
        _mainWindow.IsOpen = true;
        _floatBall.IsOpen = true; // 主窗口打开时悬浮球保持显示
        _config.MainWindowVisible = true;
    }

    /// <summary>
    /// 分段结算 - 保存当前进度为快照，然后清零
    /// </summary>
    public void SplitSession()
    {
        if (_data.MapNum == 0 && _data.PortalNum == 0)
        {
            _chatGui.Print("[挖宝会计] 当前没有数据，无需分段。");
            return;
        }

        // 创建快照并保存（分段后清零，快照即本段数据）
        var snapshot = _data.CreateSnapshot(_config);

        _config.SavedSnapshots.Add(snapshot);

        // 保留最近50条
        while (_config.SavedSnapshots.Count > TreasureData.SampleCap)
            _config.SavedSnapshots.RemoveAt(0);

        // 重置当前数据
        _data.Reset();

        SaveConfig();

        var profitStr = snapshot.Profit >= 0
            ? $"+{snapshot.Profit:N0}"
            : $"{snapshot.Profit:N0}";

        _chatGui.Print($"[挖宝会计] 分段 #{_config.SavedSnapshots.Count} 已保存！" +
                       $"本段: {snapshot.MapNum}图 {snapshot.PortalNum}洞 {snapshot.BottomNum}底, 盈亏:{profitStr} G");

        _log.Info($"分段 #{_config.SavedSnapshots.Count} 已保存");
    }

    /// <summary>
    /// 重置当前段
    /// </summary>
    public void ResetSession()
    {
        RequestReset();
    }

    /// <summary>重置二次确认状态</summary>
    public bool ResetPending { get; private set; }

    public void RequestReset() => ResetPending = true;

    public void CancelReset() => ResetPending = false;

    public void ConfirmReset(bool exportFirst)
    {
        if (exportFirst) ExportCsv();
        ResetPending = false;
        _data.Reset();
        _chatGui.Print("[挖宝会计] 当前段数据已重置。");
    }

    /// <summary>重看新手引导</summary>
    public void RestartGuide()
    {
        _config.GuideDone = false;
        _mainWindow.RestartGuide();
    }

    public PriceService Prices => _prices;

    /// <summary>内置副本记录：三通道怪物感知 + 物体表门/目标检测</summary>
    private void RecordDuty()
    {
        if (!_config.SiteAutoRecord || _data.SiteMapId == null) return;
        if (_data.SiteMapId != _lastWlMap)
        {
            _lastWlMap = _data.SiteMapId;
            _data.MergeSpecialWhitelist(_api.GetAllowedSpecials(_lastWlMap));
            FullSnapshotMonsters(true); // 新副本：清空历史，全量收录在场系统怪
        }
        if ((DateTime.Now - _lastRec).TotalMilliseconds < 200) return;
        _lastRec = DateTime.Now;

        // 怪物感知：实时差集（门图与神殿统一，原规则）
        _monsterDetector.Tick();
        foreach (var w in _monsterDetector.DrainWarnings())
        {
            if ((DateTime.Now - _lastChannelWarn).TotalSeconds < 5) continue;
            _lastChannelWarn = DateTime.Now;
            _chatGui.Print($"[挖宝会计] 通道提醒: {w}");
            break;
        }
        var npcs = _monsterDetector.DrainConsensus();
        foreach (var npc in npcs)
        {
            if (string.IsNullOrEmpty(npc.Name)) continue;
            if (npc.Kind != 0 && npc.Kind != (byte)Dalamud.Game.ClientState.Objects.Enums.ObjectKind.BattleNpc)
                continue;
            var name = npc.Name;
            if (_data.IsSpecialName(name)) _data.SiteSpecial(name, npc.ObjectId);
            else if (((uint)npc.ObjectId >> 28) == 4 && (npc.OwnerId >> 28) != 1)
                _data.SiteMonsterAny(name, npc.ObjectId);
        }
        // 额外的门/目标检测仍走 ObjectTable 全表遍历
        try
        {
            var curDoors = new HashSet<ulong>();
            var curNpc = new Dictionary<ulong, uint>();
            var curAll = new Dictionary<ulong, string>();
            var calib = _config.CalibCapture ? new StringBuilder() : null;
            foreach (var obj in _objectTable)
            {
                if (obj == null) continue;
                var name = obj.Name.TextValue;
                var sigStr = $"{(int)obj.ObjectKind}|{name}|{obj.Position.X:F1},{obj.Position.Y:F1},{obj.Position.Z:F1}|{(obj.IsTargetable ? 1 : 0)}";
                curAll[obj.GameObjectId] = sigStr;
                if (calib != null && (!_prevAll.TryGetValue(obj.GameObjectId, out var old) || old != sigStr))
                    calib.AppendLine(JsonConvert.SerializeObject(new { t = DateTime.Now.ToString("HH:mm:ss.fff"), ev = old == null ? "spawn" : "state", id = ((uint)obj.GameObjectId).ToString("X8"), kind = (int)obj.ObjectKind, name, x = obj.Position.X, y = obj.Position.Y, z = obj.Position.Z, tgt = obj.IsTargetable }));
                if (obj.ObjectKind == Dalamud.Game.ClientState.Objects.Enums.ObjectKind.BattleNpc)
                {
                    curNpc[obj.GameObjectId] = obj.OwnerId;
                    // 怪物检测已交给 MonsterDetector 共识处理，此处仅保留门/陷阱信号
                }
                else if (obj.ObjectKind == Dalamud.Game.ClientState.Objects.Enums.ObjectKind.EventObj)
                {
                    curDoors.Add(obj.GameObjectId);
                    _data.SiteDoorCandidate(obj.GameObjectId, obj.Position.X, obj.Position.Y, obj.Position.Z);
                    if (_data.SiteDoorSig(obj.GameObjectId, obj.IsTargetable ? 1u : 0u))
                        _data.SiteDoorFlip(obj.GameObjectId);
                }
            }
            // 门消失=开门；陷阱/战斗怪新spawn=失败信号
            foreach (var id in _prevDoorIds)
                if (!curDoors.Contains(id)) _data.SiteDoorRemoved(id);
            foreach (var kv in curNpc)
                if (!_prevNpcIds.ContainsKey(kv.Key) && (kv.Value >> 28) != 1)
                    _data.SiteTrapSignal();
            _prevDoorIds = curDoors;
            _prevNpcIds = curNpc;
            if (calib != null)
            {
                foreach (var kv in _prevAll)
                    if (!curAll.ContainsKey(kv.Key))
                        calib.AppendLine(JsonConvert.SerializeObject(new { t = DateTime.Now.ToString("HH:mm:ss.fff"), ev = "remove", id = ((uint)kv.Key).ToString("X8"), prev = kv.Value }));
                if (calib.Length > 0)
                    File.AppendAllText(Path.Combine(_pluginInterface.ConfigDirectory.FullName, "object_capture.jsonl"), calib.ToString());
            }
            _prevAll = curAll;
            var tgt = _targetManager.Target;
            if (tgt != null && _data.SiteDoorWaiting && _config.SiteAutoDoor) _data.SiteDoorChosen(tgt.GameObjectId);
        }
        catch (Exception ex) { _log.Debug($"副本记录异常: {ex.Message}"); }
    }

    /// <summary>已快照过的怪物 ObjectId（防止换层时旧层怪被重复计入新层）</summary>
    private readonly HashSet<ulong> _snapshottedIds = new();

    /// <summary>全量收录当前在场系统 BattleNpc；进本时清空历史，换层时跳过已见过的怪</summary>
    private void FullSnapshotMonsters(bool isNewDuty = false)
    {
        try
        {
            if (isNewDuty) _snapshottedIds.Clear();
            foreach (var obj in _objectTable)
            {
                if (obj == null) continue;
                if (obj.ObjectKind != Dalamud.Game.ClientState.Objects.Enums.ObjectKind.BattleNpc) continue;
                if (_snapshottedIds.Contains(obj.GameObjectId)) continue; // 跳过已快照过的怪
                var name = obj.Name.TextValue;
                if (string.IsNullOrEmpty(name)) continue;
                if (((uint)obj.GameObjectId >> 28) != 4) continue;
                if ((obj.OwnerId >> 28) == 1) continue;
                _snapshottedIds.Add(obj.GameObjectId);
                if (_data.IsSpecialName(name)) _data.SiteSpecial(name, obj.GameObjectId);
                else _data.SiteMonsterAny(name, obj.GameObjectId);
            }
        }
        catch (Exception ex) { _log.Debug($"全量怪物快照异常: {ex.Message}"); }
    }

    #region 观测站本地待传队列（等接口秘钥后补传）
    public SiteApi Api => _api;

    /// <summary>同步预测数据并合并站点特殊怪白名单（全地图）</summary>
    public async Task SyncRecommend()
    {
        await _api.FetchRecommendAsync(_data.SiteMapId);
        _data.MergeSpecialWhitelist(_api.GetAllowedSpecials(_data.SiteMapId));
    }

    public PacketObserver Observer => _observer;
    public MonsterDetector MonsterDetector => _monsterDetector;

    public int SitePendingCount => _api.PendingCount;

    /// <summary>保留有门/有内容的层；空层丢弃。交叉差异仅提醒不删层</summary>
    private void EnqueueSiteTask(TreasureData.SiteTask t)
    {
        t.layers.RemoveAll(l => !l.cross_ok);
        if (t.layers.Count == 0) return;
        t.plugin_version = typeof(Plugin).Assembly.GetName().Version?.ToString() ?? "";
        t.nickname = _config.SiteContributor;
        // party_ids 已由每帧 SyncPartySnapshot 维护（开始时快照 + PartyList 变化同步）
        _api.Enqueue(t);
    }

    /// <summary>收集当前队伍 Entity ID（自己 + 队员，8位hex，排序去重，≤8）</summary>
    private List<string> CollectPartyIds()
    {
        var ids = new HashSet<string>();
        var lp = _objectTable.LocalPlayer;
        if (lp != null) ids.Add(((uint)lp.GameObjectId).ToString("X8"));
        for (var i = 0; i < _partyList.Length; i++)
        {
            var m = _partyList[i];
            if (m != null) ids.Add(m.EntityId.ToString("X8"));
        }
        return ids.OrderBy(x => x).Take(8).ToList();
    }

    /// <summary>队伍快照：任务进行中每帧同步，开始时即快照、PartyList 变化时更新</summary>
    private void SyncPartySnapshot()
    {
        if (_data.SiteMapId == null) return;
        _data.SetPartyIds(CollectPartyIds());
    }

    public void ExportSiteQueue()
    {
        try
        {
            Directory.CreateDirectory(ExportDir);
            var path = Path.Combine(ExportDir, $"观测站待传_{DateTime.Now:yyyyMMdd_HHmmss}.json");
            File.WriteAllText(path, _api.ExportJson());
            _chatGui.Print($"[挖宝会计] 待传队列已导出: {path}");
        }
        catch (Exception ex) { _chatGui.Print($"[挖宝会计] 导出失败: {ex.Message}"); }
    }

    public void ClearSiteQueue()
    {
        _api.Clear();
    }

    /// <summary>采集自检报告：证据链(逐层+聊天时间线+队伍ID快照+包计数)落盘供核对</summary>
    private static unsafe string GameVersion() =>
        FFXIVClientStructs.FFXIV.Client.System.Framework.Framework.Instance()->GameVersionString.ToString();

    public void ExportSelfCheck()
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
            var layers = _data.SiteVisibleLayers.Select(l => new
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
                    _config.SiteAutoDoor, _config.SiteUploadEnabled, _config.SendBackend,
                    _config.PacketObserveEnabled, _config.PacketObserveConsent, _config.PacketRawCapture,
                },
                observer = new { _observer.Status, _observer.Captured },
                party_ids_format_note = "EntityId 十六进制8位，与 ACT PartyList(11|…|id) 同源同值；过渡期上传仅自己ID，服务器内容去重兜底",
                party,
                task = new
                {
                    map_id = _data.SiteMapId,
                    layers,
                },
                pending_count = SitePendingCount,
                request_example = _data.SiteLastTask != null ? _api.BuildEnvelope(_data.SiteLastTask) : null,
                chat_timeline = _data.Events.TakeLast(200).Select(e => new { e.Time, type = e.Type.ToString(), e.Description }),
            };
            var json = JsonConvert.SerializeObject(report, Formatting.Indented);
            var path = Path.Combine(ExportDir, $"采集自检_{ts}.json");
            File.WriteAllText(path, json);
            _chatGui.Print($"[挖宝会计] 自检报告已导出: {path}");
        }
        catch (Exception ex) { _chatGui.Print($"[挖宝会计] 自检导出失败: {ex.Message}"); }
    }
    #endregion

    /// <summary>转义队伍成员引用占位符：把 &lt;1&gt;~&lt;8&gt; 换成全角尖括号，避免被 FF14 识别为小队成员名，按字符原样发送</summary>
    private static string EscapeMemberRefs(string text)
    {
        for (int i = 1; i <= 8; i++)
            text = text.Replace($"<{i}>", $"＜{i}＞");
        return text;
    }

    /// <summary>发送小队消息：邮差优先，失败回退默语+剪贴板</summary>
    public void SendParty(string text)
    {
        text = EscapeMemberRefs(text);
        switch (_config.SendBackend)
        {
            case 1:
                _nativeQueue.Enqueue(text); // 主线程原生发送
                break;
            case 2:
                _partyFallback.Enqueue(text);
                break;
            default:
                // 异步发送，避免 HTTP/IPC 阻塞 UI 造成卡顿
                Task.Run(() =>
                {
                    if (!_bridge.TrySend("/p " + text)) _partyFallback.Enqueue(text);
                });
                break;
        }
    }

    /// <summary>主线程排空原生发送队列（不依赖邮差）</summary>
    private void DrainNativeQueue()
    {
        while (_nativeQueue.TryDequeue(out var t))
            if (!NativeChat.TrySendNative("/p " + t)) _partyFallback.Enqueue(t);
    }

    /// <summary>浏览器打开宝库观测站</summary>
    public void OpenObservatory()
    {
        try
        {
            Process.Start(new ProcessStartInfo("https://heikadi.top/FF14ds/WBKJ/deep/index.php") { UseShellExecute = true });
        }
        catch (Exception ex) { _chatGui.Print($"[挖宝会计] 打开观测站失败: {ex.Message}"); }
    }

    /// <summary>主线程排空回退队列（默语+剪贴板）</summary>
    private void DrainPartyFallback()
    {
        while (_partyFallback.TryDequeue(out var t))
        {
            _chatGui.Print(t);
            ImGui.SetClipboardText(t);
            _chatGui.Print("[挖宝会计] 邮差不可用，已复制剪贴板可粘贴到小队");
        }
    }

    /// <summary>提醒发送：0默语 1小队</summary>
    public void SendReminder(int channel, string text)
    {
        text = EscapeMemberRefs(text);
        if (channel == 1) SendParty(text);
        else _chatGui.Print($"[挖宝会计] {text}");
    }

    /// <summary>预测显示发送：按 ForecastChannel 选择小队或默语（默认默语）；小队走内置原生队列避免异步延迟</summary>
    private void SendForecast(string text)
    {
        if (_config.ForecastChannel == 1) _nativeQueue.Enqueue(text);
        else _chatGui.Print(text);
    }

    /// <summary>选门等待时：按当前层「怪物组合」查询站点统计，推荐成功率最高的门（10 秒节流）</summary>
    private void DoorAdviceNotify()
    {
        if (!_config.DoorAdviceEnabled) return;
        if (_api.Recommend == null) return;
        if (!_data.SiteDoorWaiting) return;
        var now = DateTime.Now;
        if ((now - _lastDoorAdviceAt).TotalSeconds < 10) return;
        var mapId = _data.SiteMapId;
        if (string.IsNullOrEmpty(mapId)) return;

        var cur = _data.SiteVisibleLayers.LastOrDefault();
        if (cur == null) return;
        // 只显示本层已监控到的怪物组合；未监控到代表怪时不预测（不回退整体样本）
        if (string.IsNullOrEmpty(cur.monster)) return;
        var specials = cur.special_monsters.OfType<Dictionary<string, object>>()
            .Select(d => (name: d["name"].ToString()!, count: Convert.ToInt32(d["count"]))).ToList();
        var stats = _api.GetDoorStats(mapId, cur.layer_num, cur.monster, specials);
        if (stats.Count == 0) return;

        var combo = cur.monster;
        if (specials.Count > 0) combo += "+" + string.Join("+", specials.Select(s => s.name));
        var top = stats[0]; // Wilson 95% 置信下界最高者（观测站默认排序）
        // 各门按左/中/右固定顺序列出置信下界（Wilson 95%）
        var doorRates = string.Join(" ", stats
            .OrderBy(s => s.Door == "左" ? 0 : s.Door == "中" ? 1 : s.Door == "右" ? 2 : 3)
            .Select(s => $"{s.Door}门{s.Wilson * 100:F1}%"));
        var msg = $"[挖宝会计] 第{cur.layer_num}层 {combo}，推荐{top.Door}门（置信下界{top.Wilson * 100:F1}%），样本{top.Total}，各门 置信下界 {doorRates}";
        if (_config.DoorAdviceChannel == 1) _nativeQueue.Enqueue(msg);
        else SendForecast(msg);
        _lastDoorAdviceAt = now;
    }

    /// <summary>宝箱打开后：推送下一层的全站样本选门预测</summary>
    private void PushNextLayerForecast()
    {
        if (!_config.DoorAdviceEnabled) return;
        if (_api.Recommend == null) return;
        var mapId = _data.SiteMapId;
        if (string.IsNullOrEmpty(mapId)) return;

        // 当前层号+1 = 下一层
        var curLayers = _data.SiteVisibleLayers;
        var curLayerNum = curLayers.Count > 0 ? curLayers[^1].layer_num : 0;
        var nextLayer = curLayerNum + 1;

        // 用当前层的怪物组合预测下一层（同图怪物组合通常跨层相似）
        var cur = curLayers.LastOrDefault();
        if (cur == null || string.IsNullOrEmpty(cur.monster)) return;

        var specials = cur.special_monsters.OfType<Dictionary<string, object>>()
            .Select(d => (name: d["name"].ToString()!, count: Convert.ToInt32(d["count"]))).ToList();

        // 先查下一层同组合，无数据则查下一层整体
        var stats = _api.GetDoorStats(mapId, nextLayer, cur.monster, specials);
        if (stats.Count == 0)
            stats = _api.GetDoorStats(mapId, nextLayer, null, new List<(string, int)>());
        if (stats.Count == 0) return;

        var top = stats[0];
        var combo = cur.monster + (specials.Count > 0 ? "+" + string.Join("+", specials.Select(s => s.name)) : "");
        var doorRates = string.Join(" ", stats
            .OrderBy(s => s.Door == "左" ? 0 : s.Door == "中" ? 1 : s.Door == "右" ? 2 : 3)
            .Select(s => $"{s.Door}门{s.Wilson * 100:F1}%"));
        var msg = $"[挖宝会计] 第{nextLayer}层预测 {combo} → 推荐{top.Door}门（置信{top.Wilson * 100:F1}%，样本{top.Total}）各门 {doorRates}";
        SendForecast(msg);
    }

    #region 会话存档（掉线保护）
    private DateTime _lastSessionSave = DateTime.MinValue;

    private string SessionPath => Path.Combine(_pluginInterface.ConfigDirectory.FullName, "session.json");

    private void SaveSession()
    {
        try
        {
            File.WriteAllText(SessionPath, JsonConvert.SerializeObject(_data.ExportState()));
            _lastSessionSave = DateTime.Now;
        }
        catch (Exception ex) { _log.Debug($"会话存档失败: {ex.Message}"); }
    }

    private void LoadSession()
    {
        try
        {
            if (!_config.PersistSession || !File.Exists(SessionPath)) return;
            var s = JsonConvert.DeserializeObject<TreasureData.SessionState>(File.ReadAllText(SessionPath));
            if (s != null) _data.ImportState(s);
        }
        catch (Exception ex) { _log.Debug($"会话读档失败: {ex.Message}"); }
    }
    #endregion

    /// <summary>掷选门骰子并发送小队</summary>
    public string RollDiceAndSend(int choices)
    {
        var r = choices == 3 ? new[] { "左", "中", "右" }[_diceRng.Next(3)] : new[] { "左", "右" }[_diceRng.Next(2)];
        _chatGui.Print($"[挖宝会计] 选门骰子({choices}选1): {r}");
        if (_config.DiceSendParty)
            SendParty(_config.DicePartyText.Replace("{choices}", choices.ToString()).Replace("{result}", r));
        return r;
    }

    /// <summary>
    /// 生成报表（整合版格式）
    /// channel: e=默语输出; p=复制到剪贴板供粘贴到小队
    /// 注：邮差不可用时回退默语+剪贴板
    /// </summary>
    public void SendReport(string channel)
    {
        try
        {
            var lines = ReportBuilder.Build(_data, _config);
            var text = ReportBuilder.BuildText(_data, _config);

            if (channel == "p")
            {
                // 异步逐行 /p，失败整份回退剪贴板（不阻塞 UI）
                _chatGui.Print("[挖宝会计] 报表发送中…");
                foreach (var line in lines) SendParty(line);
            }
            else
            {
                foreach (var line in lines)
                    _chatGui.Print(line);
                ImGui.SetClipboardText(text);
                _chatGui.Print("[挖宝会计] 报表已复制到剪贴板~");
            }

            _log.Info("挖宝报表已生成");
        }
        catch (Exception ex)
        {
            _log.Error($"生成报表失败: {ex.Message}");
            _chatGui.Print($"[挖宝会计] 生成报表失败: {ex.Message}");
        }
    }

    /// <summary>
    /// 按钮/命令入口：默语报表+剪贴板
    /// </summary>
    public void SendResult() => SendReport("e");

    /// <summary>
    /// 设置窗口开关（配置标志与窗口状态同步）
    /// </summary>
    public void ToggleSettings()
    {
        _config.SettingsWindowVisible = !_config.SettingsWindowVisible;
        _settingsWindow.IsOpen = _config.SettingsWindowVisible;
    }

    /// <summary>
    /// 设置页测试邮差连接
    /// </summary>
    public void TestPostNamazu()
    {
        _bridge.ProbeIpc();
        bool ok = _bridge.TrySend("/e 挖宝会计×鲶鱼精邮差 连接测试");
        _chatGui.Print(ok
            ? $"[挖宝会计] 邮差连接成功！({_bridge.Status})"
            : $"[挖宝会计] 邮差连接失败({_bridge.Status})，将使用剪贴板方案。");
    }

    public string BridgeStatus => _bridge.Status;

    /// <summary>当前段地图数（设置页预览用）</summary>
    public int DataMapNum => _data.MapNum;

    public void RefreshBridge() => _bridge.ProbeIpc();

    #region 成果导出

    /// <summary>插件配置目录（跨版本保留，用于头像等持久文件）</summary>
    public string ConfigDirectory => _pluginInterface.ConfigDirectory.FullName;

    private string ExportDir
    {
        get
        {
            var dir = Path.Combine(_pluginInterface.ConfigDirectory.FullName, "exports");
            Directory.CreateDirectory(dir);
            return dir;
        }
    }

    /// <summary>导出分段历史为CSV（UTF8 BOM，Excel可直接打开）</summary>
    public void ExportCsv()
    {
        try
        {
            var sb = new StringBuilder();
            sb.AppendLine("时间,地图数,绿图数,洞数,底数,神殿数,洋葱成功,洋葱失败,宝团成功,宝团失败,大象成功,大象失败,系统金(G),工资交易(G),工资支出(G),传送费(G),买图(G),收入(G),成本(G),盈亏(G),物品,路线");

            var rows = _config.SavedSnapshots;
            if (rows.Count == 0)
                rows = new System.Collections.Generic.List<SessionSnapshot> { _data.CreateSnapshot(_config) };

            foreach (var s in rows)
            {
                sb.AppendLine(string.Join(",",
                    s.Time.ToString("yyyy-MM-dd HH:mm:ss"),
                    s.MapNum, s.GreenMapNum, s.PortalNum, s.BottomNum, s.TempleNum,
                    s.OnionSuccess, s.OnionFail, s.TuanSuccess, s.TuanFail, s.ElephantSuccess, s.ElephantFail,
                    s.Gil.ToString("F0"), s.WorkMoney.ToString("F0"),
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

    private static string CsvField(string s)
    {
        if (string.IsNullOrEmpty(s)) return "\"\"";
        return "\"" + s.Replace("\"", "\"\"") + "\"";
    }

    /// <summary>导出当前报表为TXT</summary>
    public void ExportTxt()
    {
        try
        {
            var text = $"挖宝会计报表　{DateTime.Now:yyyy-MM-dd HH:mm:ss}\n" + ReportBuilder.BuildText(_data, _config);
            var path = Path.Combine(ExportDir, $"挖宝报表_{DateTime.Now:yyyyMMdd_HHmmss}.txt");
            File.WriteAllText(path, text, new UTF8Encoding(true));
            _chatGui.Print($"[挖宝会计] 报表已导出: {path}");
        }
        catch (Exception ex)
        {
            _chatGui.Print($"[挖宝会计] 导出TXT失败: {ex.Message}");
        }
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

    #endregion

    /// <summary>
    /// 打开设置界面
    /// </summary>
    private void OpenConfigUI()
    {
        _config.SettingsWindowVisible = true;
        _settingsWindow.IsOpen = true;
    }

    #endregion

    #region UI 绘制

    /// <summary>读当前金币余额（FFXIVClientStructs InventoryManager）</summary>
    private static unsafe long ReadGil()
    {
        try
        {
            var m = FFXIVClientStructs.FFXIV.Client.Game.InventoryManager.Instance();
            return m == null ? -1 : m->GetGil();
        }
        catch { return -1; }
    }

    /// <summary>最近悬停物品名（20 秒窗口，Lumina Item 名称）</summary>
    private string RecentItemName(DateTime now)
    {
        if (_lastHoverItem == 0 || (now - _lastHoverAt).TotalSeconds > 20) return "";
        if (_itemNameCache.TryGetValue(_lastHoverItem, out var name)) return name;
        try
        {
            var row = _dataManager.GetExcelSheet<Lumina.Excel.Sheets.Item>()?.GetRowOrDefault(_lastHoverItem);
            name = row?.Name.ToString() ?? "";
            _itemNameCache[_lastHoverItem] = name;
            return name;
        }
        catch { return ""; }
    }

    /// <summary>金币余额差值检测买图：余额减少 + 悬停物品名为宝图 → 记录买图支出</summary>
    private void TrackMapPurchase()
    {
        var now = DateTime.Now;
        if ((now - _lastGilPoll).TotalMilliseconds < 300) return;
        _lastGilPoll = now;

        var hover = _gameGui.HoveredItem;
        if (hover != 0)
        {
            var h = hover;
            if (h > 1_000_000) h -= 1_000_000; // HQ 物品 ID 偏移
            if (h > 0 && h <= uint.MaxValue)
            {
                _lastHoverItem = (uint)h;
                _lastHoverAt = now;
            }
        }

        long gil = ReadGil();
        if (gil < 0) return;
        if (_lastGil < 0) { _lastGil = gil; return; }
        if (gil >= _lastGil) { _lastGil = gil; return; }

        var delta = _lastGil - gil; // 支出额（G）
        _lastGil = gil;

        var itemName = RecentItemName(now);
        if (string.IsNullOrEmpty(itemName) || !itemName.Contains("地图")) return;

        _data.AddMapPurchaseCost(delta);
        _chatGui.Print($"[挖宝会计] 自动记录买图: {itemName} ≈ {delta:N0} G");
    }

    private bool _wasMainOpenBeforeCutscene;

    private void DrawUI()
    {
        bool inCutscene = _condition[Dalamud.Game.ClientState.Conditions.ConditionFlag.WatchingCutscene]
                       || _condition[Dalamud.Game.ClientState.Conditions.ConditionFlag.WatchingCutscene78]
                       || _condition[Dalamud.Game.ClientState.Conditions.ConditionFlag.OccupiedInCutSceneEvent]
                       || _condition[Dalamud.Game.ClientState.Conditions.ConditionFlag.BetweenAreas]
                       || _condition[Dalamud.Game.ClientState.Conditions.ConditionFlag.BetweenAreas51];

        // 过场动画保护：记住进入前的窗口状态，过场期间强制保持，结束后恢复
        if (inCutscene)
        {
            if (!_wasMainOpenBeforeCutscene && _mainWindow.IsOpen)
                _wasMainOpenBeforeCutscene = true;
            // 强制保持窗口打开，防止 Dalamud/游戏引擎在过场时重置
            if (_wasMainOpenBeforeCutscene)
                _mainWindow.IsOpen = true;
            _floatBall.IsOpen = true;
        }
        else if (_wasMainOpenBeforeCutscene)
        {
            _wasMainOpenBeforeCutscene = false;
            // 过场结束，恢复之前的状态
            if (_config.MainWindowVisible)
                _mainWindow.IsOpen = true;
        }

        _data.TrimEvents();
        DrainNativeQueue();
        DrainPartyFallback();
        _api.Tick();
        _observer.Tick();
        _data.SiteTick(DateTime.Now);
        _floorDetector.Tick();

        // RecordDuty 始终运行（怪物检测不能因过场中断，否则会漏掉存量怪）
        RecordDuty();
        if (!inCutscene)
        {
            DoorAdviceNotify();
            SyncPartySnapshot();
            TrackMapPurchase();
        }

        if (_config.PersistSession && (DateTime.Now - _lastSessionSave).TotalSeconds > 15) SaveSession();
        _windowSystem.Draw();
    }

    #endregion

    #region 生命周期

    public void Dispose()
    {
        // 规范：插件卸载时结算进行中的采集任务，end_reason="plugin_unload"
        var unloadedTask = _data.SiteEnd("plugin_unload");
        if (unloadedTask != null) EnqueueSiteTask(unloadedTask);

        if (_config.PersistSession) SaveSession();
        _monsterDetector.Dispose();
        _predictor.Dispose();
        _floorDetector.Dispose();
        _observer.Dispose();
        _logParser?.Dispose();
        _commandManager.RemoveHandler(CommandName);
        _commandManager.RemoveHandler(ShortCommandName);
        _windowSystem.RemoveAllWindows();

        _pluginInterface.UiBuilder.Draw -= DrawUI;
        _pluginInterface.UiBuilder.OpenConfigUi -= OpenConfigUI;

        // 最后保存一次
        SaveConfig();

        _log.Info("挖宝会计插件已卸载");
    }

    #endregion
}
