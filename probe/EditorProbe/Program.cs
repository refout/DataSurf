using System;
using System.Linq;
using Avalonia;

namespace EditorProbe;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        App.SelfTest = args.Contains("--selftest", StringComparer.OrdinalIgnoreCase);
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .LogToTrace();
}
