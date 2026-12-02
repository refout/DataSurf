using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;

namespace DataSurf.Desktop;

/// <summary>
/// 桌面外壳。界面结构先立骨架，具体视图按原型稿逐步替换；
/// 目前只保证窗口、明暗主题与可嵌入的编辑区位置就位。
/// </summary>
public static class DesktopShell
{
    public static int Run() =>
        AppBuilder.Configure<DesktopApp>()
            .UsePlatformDetect()
            .LogToTrace()
            .StartWithClassicDesktopLifetime(Array.Empty<string>());
}

internal sealed class DesktopApp : Application
{
    public override void Initialize()
    {
        Styles.Add(new FluentTheme());
        RequestedThemeVariant = ThemeVariant.Dark;
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = new ShellWindow();
        }

        base.OnFrameworkInitializationCompleted();
    }
}

internal sealed class ShellWindow : Window
{
    public ShellWindow()
    {
        Title = "DataSurf";
        Width = 1280;
        Height = 800;
        MinWidth = 900;
        MinHeight = 560;
        Background = new SolidColorBrush(Color.Parse("#1b1f24"));

        var title = new TextBlock
        {
            Text = "DataSurf",
            FontSize = 13,
            FontWeight = FontWeight.SemiBold,
            Foreground = new SolidColorBrush(Color.Parse("#e6edf3")),
            Margin = new Thickness(12, 8, 12, 8)
        };

        var placeholder = new TextBlock
        {
            Text = "外壳已就位。连接树、编辑器与结果网格按原型稿接入。",
            FontSize = 12,
            Foreground = new SolidColorBrush(Color.Parse("#8b95a1")),
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center
        };

        var header = new Border
        {
            Child = title,
            Background = new SolidColorBrush(Color.Parse("#22272e"))
        };
        DockPanel.SetDock(header, Dock.Top);

        Content = new DockPanel
        {
            Children = { header, placeholder }
        };
    }
}
