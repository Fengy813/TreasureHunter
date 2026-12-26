using FFXIVClientStructs.FFXIV.Client.System.String;
using FFXIVClientStructs.FFXIV.Client.UI;

namespace TreasureHunter;

/// <summary>
/// 内置原生聊天发送 - 走游戏 Shell 命令执行器（RaptureShellModule.ExecuteCommandInner），
/// 不依赖鲶鱼精邮差。必须在主线程调用；失败返回 false 由上层回退。
/// </summary>
public static class NativeChat
{
    public static unsafe bool TrySendNative(string command)
    {
        try
        {
            var ui = UIModule.Instance();
            if (ui == null) return false;
            var shell = ui->GetRaptureShellModule();
            if (shell == null) return false;
            var s = Utf8String.FromString(command);
            shell->ExecuteCommandInner(s, ui);
            s->Dtor();
            return true;
        }
        catch
        {
            return false;
        }
    }
}
