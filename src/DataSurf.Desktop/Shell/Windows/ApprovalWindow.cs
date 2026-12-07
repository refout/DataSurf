using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using DataSurf.Desktop.Localization;
using DataSurf.Workspace;

namespace DataSurf.Desktop.Shell.Windows;
/// <summary>
/// 智能体写操作的审批弹窗：显示连接、来源和完整语句，人点批准才继续。
/// 关窗、超时都算拒绝，弹窗自己记着剩余秒数。
/// </summary>
internal sealed class ApprovalWindow : Window
{
    private readonly TaskCompletionSource<bool> _result = new();
    private readonly DispatcherTimer _timer;
    private readonly TextBlock _countdown = new();
    private DateTimeOffset _deadline;

    public ApprovalWindow(ApprovalRequest request, TimeSpan wait)
    {
        Title = Ui.T("Agent Write Request");
        Width = 560;
        Height = 380;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = Palette.Background;
        ShowInTaskbar = false;

        _deadline = DateTimeOffset.Now + wait;

        var heading = new TextBlock
        {
            Text = Ui.T("Agent Write Heading", request.Connection),
            FontSize = 14,
            FontWeight = FontWeight.SemiBold,
            Foreground = Palette.TextStrong,
            TextWrapping = TextWrapping.Wrap,
        };

        var source = new TextBlock
        {
            Text = Ui.T("Approval Source", request.Source),
            FontSize = 11,
            Foreground = Palette.Faint,
            Margin = new Thickness(0, 4, 0, 0),
        };

        var sql = new TextBox
        {
            Text = request.Statement,
            IsReadOnly = true,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            FontFamily = new FontFamily("Cascadia Mono, Consolas, monospace"),
            FontSize = 12,
            Margin = new Thickness(0, 10, 0, 0),
            VerticalContentAlignment = VerticalAlignment.Top,
            Height = 200,
        };

        _countdown.FontSize = 11;
        _countdown.Foreground = Palette.Muted;
        _countdown.VerticalAlignment = VerticalAlignment.Center;

        var reject = new Button { Content = Ui.T("Reject"), MinWidth = 80 };
        reject.Click += (_, _) => Finish(false);

        var approve = new Button { Content = Ui.T("Approve and Execute"), MinWidth = 96 };
        approve.Click += (_, _) => Finish(true);

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right,
            Children = { reject, approve },
        };

        var footer = new DockPanel { Margin = new Thickness(0, 12, 0, 0) };
        DockPanel.SetDock(_countdown, Dock.Left);
        footer.Children.Add(_countdown);
        footer.Children.Add(actions);

        Content = new StackPanel
        {
            Margin = new Thickness(18, 16, 18, 16),
            Children = { heading, source, sql, footer },
        };

        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += (_, _) =>
        {
            var left = _deadline - DateTimeOffset.Now;
            if (left <= TimeSpan.Zero)
            {
                Finish(false);
                return;
            }

            _countdown.Text = Ui.T("Countdown Remaining", $"{(int)left.TotalMinutes}:{left.Seconds:00}");
        };

        Opened += (_, _) =>
        {
            _timer.Start();
            _countdown.Text = Ui.T("Countdown Remaining", $"{(int)wait.TotalMinutes}:{wait.Seconds:00}");
        };
        Closed += (_, _) => Finish(false);
    }

    /// <summary>等待人工结论；超时与关窗都返回 false。</summary>
    public Task<bool> Result => _result.Task;

    private void Finish(bool approved)
    {
        _timer.Stop();
        if (_result.TrySetResult(approved))
        {
            Close();
        }
    }
}
