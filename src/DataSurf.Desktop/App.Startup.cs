using System.Diagnostics;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using DataSurf.Core;
using DataSurf.Desktop.Diagnostics;

namespace DataSurf.Desktop;

/// <summary>
/// 桌面应用入口：加载 XAML 与样式注册，框架初始化完成后创建主窗口并挂全局崩溃兜底。
/// </summary>
public partial class App : Application
{

    /// <summary>组合根建的会话宿主，由 DesktopShell 在启动前塞进来。</summary>
    internal static SessionHost? Host { get; set; }

    /// <summary>
    /// 自检入口回调：由宿主在 Debug / 显式开关下注入；Release 构建不引用自检程序集，
    /// 此处保持为 null，桌面正常启动不走任何自检分支。
    /// </summary>
    internal static SelfCheckCallback? SelfCheckCallback { get; set; }

    /// <summary>
    /// 截图注入点：由自检程序集在入口处注入；Release 构建不引用自检程序集，
    /// 此处保持为 null，桌面正常启动不触发任何截图分支。
    /// </summary>
    internal static IUiSnapshotSink? SnapshotSink { get; set; }

    /// <inheritdoc />
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
        StartupTrace.Mark("xaml_loaded");
        MenuStyles.Register(this);
        SpacingStyles.Register(this);
        ButtonStyles.Register(this);
        TabStyles.Register(this);
        SplitterStyles.Register(this);
        StartupTrace.Mark("styles_registered");
    }

    /// <inheritdoc />
    public override void OnFrameworkInitializationCompleted()
    {
        // 全局崩溃兜底：调度线程 / AppDomain 未处理异常写崩溃日志并弹错误框，避免无声退出。
        CrashGuard.Register();
        StartupTrace.Mark("crash_guard");

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            // 主题在开窗之前应用，避免首帧闪一下深色
            var settings = CreateSettingsAndApplyTheme();
            StartupTrace.Mark("settings_theme");

            var window = new ShellWindow(Host ?? throw new InvalidOperationException("SessionHost 未注入"), settings);
            StartupTrace.Mark("window_built");
            desktop.MainWindow = window;
            StartupTrace.Mark("main_window");

            var shotPath = EnvSwitches.UiShotPath;
            if (shotPath is null && EnvSwitches.UiEdgeCase is not null)
            {
                shotPath = EnvSwitches.UiEdgeShot;
            }
            if (shotPath is not null && SelfCheckCallback is not null)
            {
                window.Opened += async (_, _) => await SelfCheckCallback(window, desktop, shotPath);
            }

            // 冷启动计时：进程启动到主窗 Opened（首次布局完成），供 PERF 基线采集。
            if (Environment.GetEnvironmentVariable("DS_PERF_COLDSTART") == "1")
            {
                window.Opened += (_, _) =>
                {
                    var ms = (DateTime.UtcNow - Process.GetCurrentProcess().StartTime.ToUniversalTime()).TotalMilliseconds;
                    Console.WriteLine($"PERF cold_start_ms={ms:F1}");
                };
            }

            window.Opened += (_, _) => StartupTrace.Flush();
        }

        base.OnFrameworkInitializationCompleted();
    }
}
