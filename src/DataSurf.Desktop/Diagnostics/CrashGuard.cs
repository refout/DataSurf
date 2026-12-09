using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using DataSurf.Core.Diagnostics;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Diagnostics;

/// <summary>
/// 全局崩溃兜底：捕获 Avalonia 调度线程与 AppDomain 未处理异常，把异常类型、消息与栈
/// 写到 <c>%LOCALAPPDATA%\DataSurf\logs\crash-*.log</c>，并弹一个可关闭的错误框，
/// 避免进程无声退出。本兜底只负责留证与提示，不替代业务侧的空值防护。
/// </summary>
internal static class CrashGuard
{
    private static int _registered;

    /// <summary>注册全局未处理异常处理器；重复调用只挂一次。</summary>
    public static void Register()
    {
        if (Interlocked.Exchange(ref _registered, 1) == 1)
        {
            return;
        }

        Dispatcher.UIThread.UnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnAppDomainUnhandledException;
    }

    private static void OnDispatcherUnhandledException(object? sender, DispatcherUnhandledExceptionEventArgs e)
    {
        var logPath = Record(e.Exception, "dispatcher");
        ShowError(e.Exception, logPath);
        // 标记已处理，避免调度线程把异常继续往上抛导致整进程退出。
        e.Handled = true;
    }

    private static void OnAppDomainUnhandledException(object? sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is not Exception error)
        {
            return;
        }

        var logPath = Record(error, "appdomain");
        // AppDomain 未处理异常对进程已是终态；把错误框切到 UI 线程展示，不在后台线程直接开窗。
        try
        {
            Dispatcher.UIThread.Post(() => ShowError(error, logPath), DispatcherPriority.Default);
        }
        catch (Exception)
        {
            // 终态兜底不再二次抛错：日志已落盘即可。
        }
    }

    /// <summary>
    /// 把异常类型、消息与栈写入带时间戳的崩溃日志，返回日志路径；写目录或文件失败时返回 null，不再抛。
    /// </summary>
    internal static string? Record(Exception error, string source)
    {
        try
        {
            var logDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "DataSurf",
                "logs");
            Directory.CreateDirectory(logDirectory);
            var fileName = "crash-" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + ".log";
            var path = Path.Combine(logDirectory, fileName);

            var builder = new StringBuilder();
            builder.AppendLine("version=" + AppInfo.Version);
            builder.AppendLine("source=" + source);
            builder.AppendLine("at=" + DateTimeOffset.Now.ToString("O"));
            builder.AppendLine("type=" + error.GetType().FullName);
            builder.AppendLine("message=" + error.Message.ReplaceLineEndings(" "));
            builder.AppendLine();
            builder.AppendLine(error.StackTrace ?? "(no stack)");
            File.WriteAllText(path, builder.ToString(), new UTF8Encoding(false));
            return path;
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>弹一个可关闭的错误框：异常消息、栈与日志路径，关闭按钮直接关窗。</summary>
    private static void ShowError(Exception error, string? logPath)
    {
        var messageBlock = new TextBlock
        {
            Text = error.Message,
            FontSize = 12,
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Top,
        };

        var stackBlock = new TextBlock
        {
            Text = error.StackTrace ?? string.Empty,
            FontSize = 10,
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Top,
        };
        var stackScroll = new ScrollViewer
        {
            Content = stackBlock,
            MaxHeight = 200,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalAlignment = VerticalAlignment.Top,
        };

        var pathBlock = new TextBlock
        {
            Text = logPath ?? string.Empty,
            FontSize = 10,
            TextWrapping = TextWrapping.Wrap,
            Foreground = Palette.Faint,
            VerticalAlignment = VerticalAlignment.Top,
        };

        var closeButton = new Button
        {
            Content = Ui.T("Close"),
            IsDefault = true,
            MinWidth = 88,
            HorizontalAlignment = HorizontalAlignment.Right,
        };

        var panel = new StackPanel
        {
            Spacing = 10,
            Margin = new Thickness(20),
            Children = { messageBlock, stackScroll, pathBlock, closeButton },
        };

        var window = new Window
        {
            Title = Ui.T("Error"),
            Width = 480,
            Height = 420,
            Content = panel,
            WindowStartupLocation = WindowStartupLocation.CenterScreen,
            CanResize = true,
        };
        closeButton.Click += (_, _) => window.Close();
        window.Show();
    }
}
