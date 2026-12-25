using System;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using Dalamud.Plugin;
using Dalamud.Plugin.Ipc;
using Dalamud.Plugin.Services;

namespace TreasureHunter;

/// <summary>
/// 鲶鱼精邮差桥接 - 尝试调用 PostNamazu 代发游戏指令
/// 路径1: Dalamud IPC CallGate（探测候选频道名，HasAction 安全探测）
/// 路径2: 回环 HTTP POST http://127.0.0.1:{port}/command（wiki  documented 接口）
/// 都不可用时返回 false，由调用方回退剪贴板方案
/// </summary>
public class PostNamazuBridge
{
    private static readonly string[] IpcCandidates =
    {
        "PostNamazu.Command",
        "PostNamazu.DoTextCommand",
        "PostNamazu.NormalCommand",
    };

    // 禁用系统代理：避免加速器/代理劫持回环请求导致假超时
    private static readonly HttpClient Http = new(new HttpClientHandler
    {
        UseProxy = false,
        AllowAutoRedirect = false,
    })
    { Timeout = TimeSpan.FromSeconds(1.5) };

    private readonly IDalamudPluginInterface _pluginInterface;
    private readonly Configuration _config;
    private readonly IPluginLog _log;

    private ICallGateSubscriber<string, object>? _ipc;
    private string _ipcName = "";

    /// <summary>最近一次成功/探测结果描述（设置页展示）</summary>
    public string Status { get; private set; } = "未检测";

    public PostNamazuBridge(IDalamudPluginInterface pluginInterface, Configuration config, IPluginLog log)
    {
        _pluginInterface = pluginInterface;
        _config = config;
        _log = log;
        ProbeIpc();
    }

    /// <summary>安全探测 IPC 频道（不触发任何动作）</summary>
    public void ProbeIpc()
    {
        _ipc = null;
        _ipcName = "";
        foreach (var name in IpcCandidates)
        {
            try
            {
                var sub = _pluginInterface.GetIpcSubscriber<string, object>(name);
                if (sub.HasAction)
                {
                    _ipc = sub;
                    _ipcName = name;
                    Status = $"IPC 已连接: {name}";
                    return;
                }
            }
            catch (Exception ex)
            {
                _log.Debug($"探测IPC {name} 失败: {ex.Message}");
            }
        }
        Status = "未检测到邮差IPC";
    }

    /// <summary>TCP 预检：端口到底有没有人在听</summary>
    private bool PortListening(int port)
    {
        try
        {
            using var tcp = new TcpClient();
            var ar = tcp.BeginConnect("127.0.0.1", port, null, null);
            bool signaled = ar.AsyncWaitHandle.WaitOne(800);
            if (!signaled) return false;
            tcp.EndConnect(ar);
            return tcp.Connected;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// 尝试通过邮差执行一条文本指令（如 "/p xxx"）
    /// </summary>
    public bool TrySend(string command)
    {
        int mode = _config.SendMode;

        // 仅剪贴板
        if (mode == 3) return false;

        // IPC 优先（自动/仅IPC）
        if (mode == 0 || mode == 1)
        {
            if (_ipc == null) ProbeIpc();
            if (_ipc != null)
            {
                try
                {
                    _ipc.InvokeAction(command);
                    Status = $"IPC 已连接: {_ipcName}";
                    return true;
                }
                catch (Exception ex)
                {
                    _log.Warning($"邮差IPC调用失败: {ex.Message}");
                    _ipc = null;
                }
            }
            if (mode == 1)
            {
                Status = "IPC 不可用";
                return false;
            }
        }

        // HTTP（自动/仅HTTP）
        if (mode == 0 || mode == 2)
        {
            if (!PortListening(_config.PostNamazuPort))
            {
                Status = $"端口{_config.PostNamazuPort}无监听：邮差未启动或未开HTTP";
                return false;
            }
            try
            {
                var url = $"http://127.0.0.1:{_config.PostNamazuPort}/command";
                var content = new StringContent(command, Encoding.UTF8, "text/plain");
                var resp = Http.PostAsync(url, content).GetAwaiter().GetResult();
                if (resp.IsSuccessStatusCode)
                {
                    Status = $"HTTP 已连接: 端口{_config.PostNamazuPort}";
                    return true;
                }
                Status = $"HTTP 响应异常: {(int)resp.StatusCode}";
            }
            catch (TaskCanceledException)
            {
                Status = "端口有监听但1.5秒无响应：可能被其他程序占用";
            }
            catch (HttpRequestException ex)
            {
                Status = ex.InnerException is SocketException se
                    ? $"连接失败: {se.SocketErrorCode}"
                    : $"连接失败: {ex.Message}";
                _log.Debug($"邮差HTTP调用失败: {ex.Message}");
            }
            catch (Exception ex)
            {
                Status = $"HTTP 不可用: {ex.GetType().Name}";
                _log.Debug($"邮差HTTP调用失败: {ex.Message}");
            }
        }

        return false;
    }
}
