using Avalonia;
using DataSurf.Core;

namespace DataSurf.Desktop.Shell.Chrome;
/// <summary>桌面入口：把组合根交出去，剩下交给 App。</summary>
public static class DesktopShell
{
    /// <summary>装配 Avalonia 应用并启动经典桌面生命周期，返回进程退出码。</summary>
    /// <param name="host">组合根提供的会话宿主。</param>
    /// <returns>应用退出码。</returns>
    public static int Run(SessionHost host)
    {
        App.Host = host;

        return AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .LogToTrace()
            .StartWithClassicDesktopLifetime(Array.Empty<string>());
    }
}
