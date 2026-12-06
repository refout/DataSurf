using Avalonia;
using DataSurf.Core;

namespace DataSurf.Desktop.Shell;
/// <summary>桌面入口：把组合根交出去，剩下交给 App。</summary>
public static class DesktopShell
{
    public static int Run(SessionHost host)
    {
        App.Host = host;

        return AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .LogToTrace()
            .StartWithClassicDesktopLifetime(Array.Empty<string>());
    }
}
