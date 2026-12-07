using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using AvaloniaGrid = Avalonia.Controls.Grid;
using DataSurf.Abstractions;
using DataSurf.Core.Audit;
using DataSurf.Core.Diagnostics;

namespace DataSurf.Desktop.Shell.Documents;
/// <summary>
/// 会话与锁。两块网格上下摞着：上面是客户端连接，下面是拿不到锁的等待。
/// 查询语句本身来自 Core.Diagnostics，界面只负责跑和画，不另编一份 SQL。
/// </summary>
internal sealed class SessionsWindow : Window
{
    private readonly IDbSession _session;
    private readonly string _connectionName;
    private readonly ResultGridView _sessions = new();
    private readonly ResultGridView _locks = new();
    private readonly TextBlock _summary = new();
    private readonly Button _killButton = new();
    private readonly Button _blockerButton = new();
    private readonly TextBox _filter = new();

    private QueryResult? _rawSessions;
    private DateTime _snapshotAt;

    private SessionsWindow(IDbSession session, string connectionName)
    {
        _session = session;
        _connectionName = connectionName;

        Title = "会话与锁";
        Width = 1000;
        Height = 660;
        Background = Palette.Background;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        _summary.FontSize = 11;
        _summary.Foreground = Palette.Muted;
        _summary.VerticalAlignment = VerticalAlignment.Center;
        _summary.Margin = new Thickness(10, 0, 0, 0);

        _filter.Width = 200;
        _filter.Height = 28;
        _filter.PlaceholderText = "按库 / 用户 / 语句过滤";
        _filter.Margin = new Thickness(8, 0, 0, 0);
        _filter.TextChanged += (_, _) => ApplyFilter();

        _killButton.Content = "终止选中会话";
        _killButton.Foreground = Palette.Text;
        _killButton.Margin = new Thickness(0, 0, 8, 0);
        _killButton.Click += async (_, _) => await TerminateSelectedAsync();

        _blockerButton.Content = "查看阻塞语句";
        _blockerButton.Foreground = Palette.Text;
        _blockerButton.Margin = new Thickness(0, 0, 8, 0);
        _blockerButton.Click += async (_, _) => await ShowBlockerAsync();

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
            Children = { refresh, _filter, _summary },
        };
        toolbar.Children.Add(left);
        DockPanel.SetDock(_blockerButton, Dock.Right);
        toolbar.Children.Add(_blockerButton);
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

    public static Task ShowAsync(Window owner, IDbSession? session, string connectionName)
    {
        if (session is null)
        {
            return Task.CompletedTask;
        }

        var window = new SessionsWindow(session, connectionName);
        return window.ShowDialog(owner);
    }

    internal static SessionsWindow ForTest(IDbSession session, string connectionName) =>
        new(session, connectionName);

    internal string SummaryForTest => _summary.Text ?? string.Empty;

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
        if (!_session.Descriptor.Has(Capabilities.SessionMonitor))
        {
            _summary.Text = SessionQueries.Unsupported(_session.Descriptor.Id, "会话与锁");
            _killButton.IsEnabled = false;
            _blockerButton.IsEnabled = false;
            return;
        }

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
            _rawSessions = sessions;
            _snapshotAt = DateTime.Now;
            ApplyFilter();
            _locks.SetResult(locks);
            var limited = await IsLimitedVisibilityAsync(provider);
            var prefix = limited
                ? "无权查看其他会话，需要 pg_monitor 角色（或 pg_read_all_stats 权限） · "
                : string.Empty;
            _summary.Text = prefix + sessions.Rows.Count + " 个会话 · " + locks.Rows.Count + " 条锁等待 · "
                + _snapshotAt.ToString("HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture);
        }
        catch (ProviderException ex)
        {
            if (IsPermissionDenied(ex))
            {
                _summary.Text = "无权查看活动会话：需要 pg_monitor 角色（或 pg_read_all_stats 权限）";
                _sessions.SetResult(QueryResult.Empty(TimeSpan.Zero, "无权查看"));
                return;
            }

            _summary.Text = "连接已断开，显示 " + _snapshotAt.ToString("HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture)
                + " 的快照 · " + ex.Message;
        }
    }

    /// <summary>
    /// PostgreSQL 对普通账号不报错，只返回自己的会话；提前探一下可见范围，
    /// 免得用户把“只有一条”误当成服务器上只有一条。
    /// </summary>
    private async Task<bool> IsLimitedVisibilityAsync(string provider)
    {
        if (!provider.Equals("postgres", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        try
        {
            var result = await _session.ExecuteAsync(
                "select (pg_has_role(current_user, 'pg_monitor', 'member')"
                + " or pg_has_role(current_user, 'pg_read_all_stats', 'member')"
                + " or current_setting('is_superuser')::boolean) as full_visibility",
                CancellationToken.None);
            var cell = result.Rows.Count > 0 && result.Rows[0].Length > 0 ? result.Rows[0][0] : null;
            return cell is bool visible && !visible;
        }
        catch (ProviderException)
        {
            return false;
        }
    }

    private static bool IsPermissionDenied(ProviderException ex) =>
        ex.Message.Contains("permission denied", StringComparison.OrdinalIgnoreCase)
        || ex.Message.Contains("42501", StringComparison.Ordinal);

    /// <summary>过滤在本地做，不重跑 SQL；过滤后仍是同一组列。</summary>
    private void ApplyFilter()
    {
        if (_rawSessions is null)
        {
            _sessions.SetResult(null);
            return;
        }

        var needle = _filter.Text?.Trim();
        if (string.IsNullOrEmpty(needle))
        {
            _sessions.SetResult(_rawSessions);
            return;
        }

        var rows = _rawSessions.Rows
            .Where(row => row.Any(cell => cell is not null
                && Convert.ToString(cell, System.Globalization.CultureInfo.InvariantCulture)
                    ?.Contains(needle, StringComparison.OrdinalIgnoreCase) == true))
            .ToArray();
        _sessions.SetResult(_rawSessions with { Rows = rows });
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
        var isSelf = row.Length > 8 && row[^1] is true;

        // 终止自己的会话不需要审批，但同样要留痕；他人的会话先二次确认再执行
        if (!isSelf)
        {
            var confirmed = await ConfirmWindow.ShowAsync(
                this,
                "终止会话",
                "终止会话 " + pid + "（" + user + "）？",
                "该会话上正在执行的语句会被服务端中断；会话本身随后断开。此操作不可撤销。");
            if (!confirmed)
            {
                return;
            }
        }

        var statement = "select pg_terminate_backend("
            + Convert.ToInt64(pid, System.Globalization.CultureInfo.InvariantCulture) + ")";
        AuditEntry? entry = null;
        try
        {
            entry = AuditStore.Default.Begin(
                "session",
                _connectionName,
                string.Empty,
                statement,
                false,
                (isSelf ? "终止自己的会话 " : "终止他人会话 ") + pid + "（" + user + "）");
        }
        catch (AuditUnavailableException ex)
        {
            _summary.Text = "审计不可用，已放弃终止：" + ex.Message;
            return;
        }

        var started = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            await _session.ExecuteAsync(statement, CancellationToken.None);
            started.Stop();
            AuditStore.Default.Complete(entry, 0, started.Elapsed.TotalMilliseconds, "completed");
            _summary.Text = "已终止会话 " + pid;
            await LoadAsync();
        }
        catch (ProviderException ex)
        {
            started.Stop();
            AuditStore.Default.Complete(entry, 0, started.Elapsed.TotalMilliseconds, "failed", ex.Message);
            _summary.Text = ex.Message;
        }
    }

    /// <summary>锁等待行按“阻塞者 → 被阻塞者”成对排；选中后把阻塞语句整条摆出来。</summary>
    private async Task ShowBlockerAsync()
    {
        var result = _locks.Result;
        if (result is null || result.Rows.Count == 0)
        {
            _summary.Text = "当前没有锁等待";
            return;
        }

        var index = _locks.SelectedRowIndex;
        if (index < 0 || index >= result.Rows.Count)
        {
            _summary.Text = "先在锁等待里选一行";
            return;
        }

        var row = result.Rows[index];
        var blockerPid = row.Length > 0 ? Convert.ToString(row[0], System.Globalization.CultureInfo.InvariantCulture) : "?";
        var query = row.Length > 7 ? Convert.ToString(row[7], System.Globalization.CultureInfo.InvariantCulture) : null;
        await StatementWindow.ShowAsync(this, "阻塞者 " + blockerPid + " 的语句", query ?? "（语句为空）");
    }
}
