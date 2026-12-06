using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using DataSurf.Core;

namespace DataSurf.Desktop;

public partial class App
{

    /// <summary>组合根建的会话宿主，由 DesktopShell 在启动前塞进来。</summary>
    internal static SessionHost? Host { get; set; }

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            // 主题在开窗之前应用，避免首帧闪一下深色
            var settings = CreateSettingsAndApplyTheme();

            var window = new ShellWindow(Host ?? throw new InvalidOperationException("SessionHost 未注入"), settings);
            desktop.MainWindow = window;

            var shot = Environment.GetEnvironmentVariable("DS_UI_SHOT");
            if (!string.IsNullOrWhiteSpace(shot))
            {
                window.Opened += async (_, _) => await CaptureAsync(desktop, window, shot);
            }
        }

        base.OnFrameworkInitializationCompleted();
    }
}
