using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using AvaloniaGrid = Avalonia.Controls.Grid;
using DataSurf.Abstractions;
using DataSurf.Core.Diagnostics;

namespace DataSurf.Desktop;

/// <summary>
/// 会话与锁。两块网格上下摞着：上面是客户端连接，下面是拿不到锁的等待。
/// 查询语句本身来自 Core.Diagnostics，界面只负责跑和画，不另编一份 SQL。
/// </summary>
internal sealed class SessionsWindow : Window
{
    private readonly IDbSession _session;
    private readonly ResultGridView _sessions = new();
    private readonly ResultGridView _locks = new();
    private readonly TextBlock _summary = new();
    private readonly Button _killButton = new();

    private SessionsWindow(IDbSession session)
    {
        _session = session;

        Title = "会话与锁";
        Width = 1000;
        Height = 660;
        Background = Palette.Background;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        _summary.FontSize = 11;
        _summary.Foreground = Palette.Muted;
        _summary.VerticalAlignment = VerticalAlignment.Center;
        _summary.Margin = new Thickness(10, 0, 0, 0);

        _killButton.Content = "终止选中会话";
        _killButton.Foreground = Palette.Text;
        _killButton.Margin = new Thickness(0, 0, 8, 0);
        _killButton.Click += async (_, _) => await TerminateSelectedAsync();

        var refresh = new Button
        {
            Classes = { "icon" },
            Content = Icons.View("refresh", Tokens.Icon, Palette.Muted),
        };
        ToolTip.SetTip(refresh, "刷新（F5）");
        refresh.Click += async (_, _) => await LoadAsync();

        var toolbar = new DockPanel
        {
            Margin = new Thickness(Tokens.Space4, 0, Tokens.Space3, 0),
            LastChildFill = false,
        };
        var left = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 2,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { refresh, _summary },
        };
        toolbar.Children.Add(left);
        DockPanel.SetDock(_killButton, Dock.Right);
        toolbar.Children.Add(_killButton);

        var upper = Section("会话", _sessions);
        var lower = Section("锁等待", _locks);

        var grid = new AvaloniaGrid { RowDefinitions = new RowDefinitions("3*,3,2*") };
        grid.Children.Add(upper);
        grid.Children.Add(lower);
        AvaloniaGrid.SetRow(upper, 0);
        AvaloniaGrid.SetRow(lower, 2);

        var splitter = new GridSplitter
        {
            Height = 3,
            Background = Palette.Border,
            ResizeDirection = GridResizeDirection.Rows,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        grid.Children.Add(splitter);
        AvaloniaGrid.SetRow(splitter, 1);

        var root = new DockPanel { Children = { toolbar, grid } };
        DockPanel.SetDock(toolbar, Dock.Top);
        Content = root;

        AddHandler(KeyDownEvent, (_, e) =>
        {
            if (e.Key == Avalonia.Input.Key.F5)
            {
                _ = LoadAsync();
                e.Handled = true;
            }
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);

        Opened += async (_, _) => await LoadAsync();
    }

    public static Task ShowAsync(Window owner, IDbSession? session)
    {
        if (session is null)
        {
            return Task.CompletedTask;
        }

        var window = new SessionsWindow(session);
        return window.ShowDialog(owner);
    }

    private static Control Section(string title, ResultGridView view)
    {
        var label = new TextBlock
        {
            Text = title,
            FontSize = 12,
            FontWeight = FontWeight.SemiBold,
            Foreground = Palette.Muted,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(10, 0, 0, 0),
        };

        var header = new Border
        {
            Background = Palette.SurfaceAlt,
            Child = label,
        };

        var body = new DockPanel { Children = { header, view } };
        DockPanel.SetDock(header, Dock.Top);
        return body;
    }

    private async Task LoadAsync()
    {
        var provider = _session.Descriptor.Id;
        var sessionsSql = SessionQueries.Sessions(provider);
        var locksSql = SessionQueries.Locks(provider);

        if (sessionsSql is null || locksSql is null)
        {
            _summary.Text = SessionQueries.Unsupported(provider, "会话与锁");
            return;
        }

        try
        {
            var sessions = await _session.ExecuteAsync(sessionsSql, CancellationToken.None);
            var locks = await _session.ExecuteAsync(locksSql, CancellationToken.None);
            _sessions.SetResult(sessions);
            _locks.SetResult(locks);
            _summary.Text = sessions.Rows.Count + " 个会话 · " + locks.Rows.Count + " 条锁";
        }
        catch (ProviderException ex)
        {
            _summary.Text = ex.Message;
        }
    }

    /// <summary>终止会话要连库再发一条 pg_terminate_backend；pid 从会话网格里取第一列。</summary>
    private async Task TerminateSelectedAsync()
    {
        var result = _sessions.Result;
        if (result is null || result.Rows.Count == 0)
        {
            _summary.Text = "没有可终止的会话";
            return;
        }

        var index = _sessions.SelectedRowIndex;
        if (index < 0 || index >= result.Rows.Count)
        {
            index = 0;
        }

        var row = result.Rows[index];
        var pid = row.Length > 0 ? row[0] : null;
        if (pid is null)
        {
            return;
        }

        var user = row.Length > 1 ? Convert.ToString(row[1], System.Globalization.CultureInfo.InvariantCulture) : "?";
        var confirmed = await ConfirmWindow.ShowAsync(
            this,
            "终止会话",
            "终止会话 " + pid + "（" + user + "）？",
            "该会话上正在执行的语句会被服务端中断；会话本身随后断开。此操作不可撤销。");
        if (!confirmed)
        {
            return;
        }

        try
        {
            await _session.ExecuteAsync(
                "select pg_terminate_backend(" + Convert.ToInt64(pid, System.Globalization.CultureInfo.InvariantCulture) + ")",
                CancellationToken.None);
            _summary.Text = "已终止会话 " + pid;
            await LoadAsync();
        }
        catch (ProviderException ex)
        {
            _summary.Text = ex.Message;
        }
    }
}
