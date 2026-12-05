using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Abstractions;

namespace DataSurf.Desktop;

/// <summary>角色/用户列表：查询 pg_roles，支持新建、修改、删除和刷新。</summary>
internal sealed class RoleManagerWindow : Window
{
    private readonly IDbSession _session;
    private readonly ListBox _list = new() { Margin = new Thickness(0) };
    private readonly TextBox _filter = new() { PlaceholderText = "筛选角色" };
    private readonly TextBlock _summary = new() { FontSize = 12, Foreground = Palette.Muted, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _status = new() { FontSize = 11, Foreground = Palette.Muted };
    private readonly Button _modify = new() { Content = "修改…", MinWidth = 80 };
    private readonly Button _drop = new() { Content = "删除…", MinWidth = 80 };
    private readonly Button _create = new() { Content = "新建…", MinWidth = 80, IsDefault = true };
    private RoleRow[] _rows = Array.Empty<RoleRow>();

    private sealed record RoleRow(string Name, bool Login, bool Superuser, bool CreateDb, bool CreateRole, bool Inherit, bool Replication, bool BypassRls, int ConnectionLimit, string? ValidUntil)
    {
        public string Detail =>
            (Login ? "登录" : "不可登录")
            + (Superuser ? " · 超级用户" : string.Empty)
            + (CreateDb ? " · 建库" : string.Empty)
            + (CreateRole ? " · 建角色" : string.Empty)
            + (Replication ? " · 复制" : string.Empty)
            + (BypassRls ? " · 绕过 RLS" : string.Empty)
            + (ConnectionLimit >= 0 ? " · 连接 " + ConnectionLimit : string.Empty);
    }

    private RoleManagerWindow(IDbSession session)
    {
        _session = session;
        Title = "角色和用户";
        Width = 760;
        Height = 620;
        MinWidth = 680;
        MinHeight = 480;
        Background = Palette.Background;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        _filter.TextChanged += (_, _) => Rebuild();
        _list.SelectionChanged += (_, _) => UpdateButtons();
        _list.DoubleTapped += async (_, _) => await ModifyAsync();

        _create.Click += async (_, _) => await CreateAsync();
        _modify.Click += async (_, _) => await ModifyAsync();
        _drop.Click += async (_, _) => await DropAsync();
        var refresh = new Button { Content = "刷新", MinWidth = 72 };
        refresh.Click += async (_, _) => await ReloadAsync();
        var close = new Button { Content = "关闭", MinWidth = 72, IsCancel = true };
        close.Click += (_, _) => Close();

        var toolbar = new DockPanel { Margin = new Thickness(12, 10, 12, 8) };
        var createPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Children = { _create, _modify, _drop, refresh, close },
        };
        DockPanel.SetDock(createPanel, Dock.Right);
        toolbar.Children.Add(createPanel);
        toolbar.Children.Add(_filter);

        var listHost = new Border
        {
            Margin = new Thickness(12, 0, 12, 8),
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Child = _list,
        };

        var footer = new DockPanel { Margin = new Thickness(12, 0, 12, 10) };
        DockPanel.SetDock(_summary, Dock.Right);
        footer.Children.Add(_summary);
        footer.Children.Add(_status);

        var root = new DockPanel();
        DockPanel.SetDock(toolbar, Dock.Top);
        DockPanel.SetDock(footer, Dock.Bottom);
        root.Children.Add(toolbar);
        root.Children.Add(footer);
        root.Children.Add(listHost);
        Content = root;
        ClientSize = new Size(760, 620);
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                Close();
            }
        };
    }

    public static async Task ShowAsync(Window owner, IDbSession session)
    {
        var window = new RoleManagerWindow(session);
        await window.ReloadAsync();
        await window.ShowDialog(owner);
    }

    internal static RoleManagerWindow CreateForDebug(IDbSession session) => new(session);

    internal Task LoadForDebugAsync() => ReloadAsync();

    private async Task ReloadAsync()
    {
        try
        {
            var result = await _session.ExecuteAsync(
                """
                select rolname, rolcanlogin, rolsuper, rolcreatedb, rolcreaterole,
                       rolinherit, rolreplication, rolbypassrls, rolconnlimit, rolvaliduntil
                from pg_roles
                order by rolname
                """,
                CancellationToken.None);
            _rows = result.Rows.Select(row => new RoleRow(
                Convert.ToString(row[0]) ?? string.Empty,
                Convert.ToBoolean(row[1]),
                Convert.ToBoolean(row[2]),
                Convert.ToBoolean(row[3]),
                Convert.ToBoolean(row[4]),
                Convert.ToBoolean(row[5]),
                Convert.ToBoolean(row[6]),
                Convert.ToBoolean(row[7]),
                Convert.ToInt32(row[8]),
                row[9] is DateTime date ? date.ToString("yyyy-MM-dd") : Convert.ToString(row[9]))).ToArray();
            Rebuild();
            _status.Text = "已读取 " + _rows.Length + " 个角色";
        }
        catch (ProviderException ex)
        {
            _status.Text = "读取角色失败：" + ex.Message;
        }
    }

    private void Rebuild()
    {
        var token = _filter.Text?.Trim() ?? string.Empty;
        var visible = _rows
            .Where(row => token.Length == 0 || row.Name.Contains(token, StringComparison.OrdinalIgnoreCase))
            .ToArray();
        _list.ItemsSource = visible.Select(row => row.Name + "    " + row.Detail).ToArray();
        _summary.Text = visible.Length + " / " + _rows.Length;
        UpdateButtons();
    }

    private RoleRow? Selected
    {
        get
        {
            var index = _list.SelectedIndex;
            var token = _filter.Text?.Trim() ?? string.Empty;
            var visible = _rows
                .Where(row => token.Length == 0 || row.Name.Contains(token, StringComparison.OrdinalIgnoreCase))
                .ToArray();
            return index >= 0 && index < visible.Length ? visible[index] : null;
        }
    }

    private void UpdateButtons()
    {
        var selected = Selected is not null;
        _modify.IsEnabled = selected;
        _drop.IsEnabled = selected;
    }

    private async Task CreateAsync()
    {
        if (await RoleEditorWindow.ShowCreateAsync(this, _session))
        {
            await ReloadAsync();
        }
    }

    private async Task ModifyAsync()
    {
        if (Selected is not { } selected)
        {
            return;
        }

        if (await RoleEditorWindow.ShowModifyAsync(this, _session, selected.Name))
        {
            await ReloadAsync();
        }
    }

    private async Task DropAsync()
    {
        if (Selected is not { } selected)
        {
            return;
        }

        try
        {
            var current = await _session.ExecuteAsync("select current_user", CancellationToken.None);
            var currentUser = current.Rows.Count > 0 ? Convert.ToString(current.Rows[0][0]) : null;
            if (selected.Name.Equals(currentUser, StringComparison.OrdinalIgnoreCase))
            {
                _status.Text = "不能删除当前连接使用的角色";
                return;
            }
        }
        catch (ProviderException)
        {
            // 读不到 current_user 时交给服务器在 DROP 时拒绝。
        }

        var confirmed = await DropConfirmWindow.ShowAsync(
            this,
            "删除角色",
            "确认删除这个角色？",
            selected.Name,
            "角色拥有的对象会阻止删除；需要先转移所有权或删除对象。");
        if (!confirmed)
        {
            return;
        }

        try
        {
            await _session.ExecuteAsync(
                "drop role " + Quote(selected.Name),
                CancellationToken.None);
            _status.Text = "已删除 " + selected.Name;
            await ReloadAsync();
        }
        catch (ProviderException ex)
        {
            _status.Text = "删除失败：" + ex.Message;
        }
    }

    private static string Quote(string identifier) =>
        "\"" + identifier.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
}
