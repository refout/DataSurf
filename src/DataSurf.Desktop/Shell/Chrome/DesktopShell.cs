using Avalonia;
using DataSurf.Core;
using DataSurf.Desktop.Diagnostics;

namespace DataSurf.Desktop.Shell.Chrome;
/// <summary>桌面入口：把组合根交出去，剩下交给 App。</summary>
public static class DesktopShell
{
    /// <summary>装配 Avalonia 应用并启动经典桌面生命周期，返回进程退出码。</summary>
    /// <param name="host">组合根提供的会话宿主。</param>
    /// <returns>应用退出码。</returns>
    public static int Run(SessionHost host) => Run(host, null);

    /// <summary>自检入口注入重载：仅 Debug / 内部构建由宿主调用，Release 走无参重载。</summary>
    /// <param name="host">组合根提供的会话宿主。</param>
    /// <param name="selfCheck">自检入口回调；正常启动传 null。</param>
    internal static int Run(SessionHost host, SelfCheckCallback? selfCheck)
    {
        App.Host = host;
        App.SelfCheckCallback = selfCheck;
        StartupTrace.Mark("shell_builder");

        return AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .LogToTrace()
            .StartWithClassicDesktopLifetime(Array.Empty<string>());
    }
}
