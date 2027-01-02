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
        Utf8String* s = null;
        try
        {
            var ui = UIModule.Instance();
            if (ui == null) return false;
            var shell = ui->GetRaptureShellModule();
            if (shell == null) return false;
            s = Utf8String.FromString(command);
            if (s == null) return false;
            shell->ExecuteCommandInner(s, ui);
            return true;
        }
        catch
        {
            return false;
        }
        finally
        {
            // Dtor(true) 释放内部缓冲并归还非托管内存，避免每次发送泄漏
            if (s != null)
                s->Dtor(true);
        }
    }
}
