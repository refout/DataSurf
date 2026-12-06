using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using AvaloniaEdit;
using DataSurf.Abstractions;

namespace DataSurf.Desktop.Schema.Windows;
/// <summary>
/// PostgreSQL 角色/用户编辑器。角色属性全部落在 pg_roles 上，
/// 密码只能写不能读，修改时留空表示保持原密码。
/// </summary>
internal sealed class RoleEditorWindow : Window
{
    private readonly IDbSession _session;
    private readonly bool _create;
    private readonly string? _originalName;

    private readonly TextBox _name = new();
    private readonly TextBox _password = new();
    private readonly TextBox _validUntil = new();
    private readonly TextBox _connectionLimit = new();
    private readonly TextBox _comment = new();
    private readonly TextBox _members = new() { PlaceholderText = "成员角色，逗号分隔，可留空" };
    private readonly CheckBox _login = new() { Content = "允许登录" };
    private readonly CheckBox _superuser = new() { Content = "超级用户" };
    private readonly CheckBox _createDb = new() { Content = "创建数据库" };
    private readonly CheckBox _createRole = new() { Content = "创建角色" };
    private readonly CheckBox _inherit = new() { Content = "继承权限" };
    private readonly CheckBox _replication = new() { Content = "复制" };
    private readonly CheckBox _bypassRls = new() { Content = "绕过行级安全" };
    private readonly TextEditor _preview = new();
    private readonly TextBlock _error = new();
    private readonly TextBlock _headerTitle = new() { FontSize = 15, FontWeight = FontWeight.SemiBold };
    private readonly Button _ok = new() { Content = "创建", MinWidth = 88, IsDefault = true };
    private readonly TextBlock _hint = new() { FontSize = 11, Foreground = Palette.Faint };

    private string _originalComment = string.Empty;
    private string _originalMembers = string.Empty;
    private bool _busy;

    private RoleEditorWindow(IDbSession session, bool create, string? role)
    {
        _session = session;
        _create = create;
        _originalName = role;

        Title = create ? "新建角色" : "修改角色";
        Width = 720;
        Height = 680;
        MinWidth = 660;
        MinHeight = 560;
        CanResize = true;
        Background = Palette.Background;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        _name.Text = role ?? string.Empty;
        _name.PlaceholderText = "角色名";
        _name.TextChanged += (_, _) =>
        {
            _headerTitle.Text = string.IsNullOrWhiteSpace(_name.Text) ? "(未命名角色)" : _name.Text;
            UpdatePreview();
        };
        _password.PlaceholderText = create ? "密码（可留空）" : "新密码（留空不修改）";
        _password.PasswordChar = '●';
        _password.TextChanged += (_, _) => UpdatePreview();
        _validUntil.Text = "infinity";
        _validUntil.PlaceholderText = "infinity 或 2027-01-01";
        _connectionLimit.Text = "-1";
        _connectionLimit.PlaceholderText = "-1 表示不限";
        foreach (var box in new[] { _validUntil, _connectionLimit })
        {
            box.TextChanged += (_, _) => UpdatePreview();
        }

        _comment.PlaceholderText = "注释";
        _comment.TextChanged += (_, _) => UpdatePreview();
        _members.TextChanged += (_, _) => UpdatePreview();

        _login.Content = "允许登录";
        _login.IsChecked = create;
        foreach (var check in new[] { _login, _superuser, _createDb, _createRole, _inherit, _replication, _bypassRls })
        {
            check.FontSize = 12;
            check.IsCheckedChanged += (_, _) => UpdatePreview();
        }

        // 默认值跟 PostgreSQL 一致，避免新建普通角色时把默认权限改掉。
        _inherit.IsChecked = true;

        _preview.IsReadOnly = true;
        _preview.ShowLineNumbers = false;
        _preview.FontFamily = FontFamily.Parse(Palette.MonoFont);
        _preview.FontSize = 12;
        _preview.Background = Palette.SurfaceAlt;
        _preview.Foreground = Palette.Code;
        _preview.Padding = new Thickness(8, 6, 8, 6);

        _error.FontSize = 11;
        _error.Foreground = Palette.Error;
        _error.TextWrapping = TextWrapping.Wrap;
        _error.VerticalAlignment = VerticalAlignment.Center;
        _error.IsVisible = false;

        _ok.Click += async (_, _) => await SubmitAsync();
        var cancel = new Button { Content = "取消", MinWidth = 88, IsCancel = true };
        cancel.Click += (_, _) => Close(false);

        _headerTitle.Text = create ? "新建角色" : "修改角色：" + role;
        _hint.Text = create ? "创建后可以用 GRANT 把角色授予其他角色。" : "密码不会回显；留空表示不修改。";

        var root = new DockPanel { Background = Palette.Background };
        var footerHost = BuildFooter(cancel);
        DockPanel.SetDock(footerHost, Dock.Bottom);
        root.Children.Add(footerHost);
        root.Children.Add(BuildContent());
        Content = root;
        ClientSize = new Size(720, 680);
        KeyDown += OnKeyDown;
    }

    public static async Task<bool> ShowCreateAsync(Window owner, IDbSession session)
    {
        var window = new RoleEditorWindow(session, true, null);
        await window.InitializeAsync();
        return await window.ShowDialog<bool>(owner);
    }

    public static async Task<bool> ShowModifyAsync(Window owner, IDbSession session, string role)
    {
        var window = new RoleEditorWindow(session, false, role);
        await window.InitializeAsync();
        return await window.ShowDialog<bool>(owner);
    }

    internal static RoleEditorWindow CreateForDebug(IDbSession session, bool create, string? role) =>
        new(session, create, role);

    internal Task InitializeForDebugAsync() => InitializeAsync();

    internal Task SubmitForDebugAsync() => SubmitAsync();

    internal void SeedSampleForDebug()
    {
        _name.Text = "ds_role_probe";
        _password.Text = "ProbePwd123";
        _login.IsChecked = true;
        _createDb.IsChecked = false;
        _comment.Text = "DataSurf 角色验证";
        UpdatePreview();
    }

    private Control BuildContent()
    {
        _headerTitle.Margin = new Thickness(16, 14, 16, 2);
        var header = new StackPanel
        {
            Margin = new Thickness(0, 0, 0, 8),
            Children =
            {
                _headerTitle,
                new TextBlock
                {
                    Text = "角色属性和成员关系会同步到服务器。",
                    FontSize = 11,
                    Foreground = Palette.Muted,
                    Margin = new Thickness(16, 2, 16, 0),
                },
            },
        };

        var form = new StackPanel
        {
            Spacing = 8,
            Margin = new Thickness(16, 0, 16, 0),
            Children =
            {
                Field("名称", _name),
                Field("密码", _password),
                Field("有效期", _validUntil),
                Field("连接限制", _connectionLimit),
                Field("成员角色", _members),
                Field("注释", _comment),
                Group("权限", new WrapPanel
                {
                    Children = { _login, _superuser, _createDb, _createRole, _inherit, _replication, _bypassRls },
                }),
                _hint,
            },
        };

        var previewLabel = new TextBlock
        {
            Text = "预览",
            FontSize = 11,
            Foreground = Palette.Muted,
            Margin = new Thickness(16, 10, 16, 4),
        };
        var previewHost = new Border
        {
            Margin = new Thickness(16, 0, 16, 12),
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Child = _preview,
            MinHeight = 130,
        };

        var body = new StackPanel { Children = { form, previewLabel, previewHost } };
        var scroll = new ScrollViewer { Content = body, VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto };
        var root = new DockPanel();
        DockPanel.SetDock(header, Dock.Top);
        root.Children.Add(header);
        root.Children.Add(scroll);
        return root;
    }

    private Control BuildFooter(Button cancel)
    {
        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right,
            Children = { cancel, _ok },
        };
        var footer = new DockPanel
        {
            Margin = new Thickness(16, 10, 16, 14),
        };
        DockPanel.SetDock(buttons, Dock.Right);
        footer.Children.Add(buttons);
        footer.Children.Add(_error);
        return new Border
        {
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(0, 1, 0, 0),
            Background = Palette.SurfaceAlt,
            Child = footer,
        };
    }

    private static Control Field(string label, Control field) => new StackPanel
    {
        Spacing = 3,
        Children =
        {
            new TextBlock { Text = label, FontSize = 11, Foreground = Palette.Muted },
            field,
        },
    };

    private static Control Group(string label, Control content) => new StackPanel
    {
        Spacing = 4,
        Children =
        {
            new TextBlock { Text = label, FontSize = 11, Foreground = Palette.Muted },
            content,
        },
    };

    private async Task InitializeAsync()
    {
        _ok.Content = _create ? "创建" : "保存";
        if (_create)
        {
            UpdatePreview();
            return;
        }

        try
        {
            var result = await _session.ExecuteWithParametersAsync(
                """
                select rolcanlogin, rolsuper, rolcreatedb, rolcreaterole,
                       rolinherit, rolreplication, rolbypassrls,
                       rolconnlimit, rolvaliduntil
                from pg_roles
                where rolname = @p1
                """,
                new object?[] { _originalName },
                DataSurf.Abstractions.SqlParameterStyle.Named,
                CancellationToken.None);
            if (result.Rows.Count == 0)
            {
                throw new ProviderException(ProviderErrorKind.Unknown, "角色不存在：" + _originalName);
            }

            var row = result.Rows[0];
            _login.IsChecked = Convert.ToBoolean(row[0]);
            _superuser.IsChecked = Convert.ToBoolean(row[1]);
            _createDb.IsChecked = Convert.ToBoolean(row[2]);
            _createRole.IsChecked = Convert.ToBoolean(row[3]);
            _inherit.IsChecked = Convert.ToBoolean(row[4]);
            _replication.IsChecked = Convert.ToBoolean(row[5]);
            _bypassRls.IsChecked = Convert.ToBoolean(row[6]);
            _connectionLimit.Text = Convert.ToString(row[7]) ?? "-1";
            _validUntil.Text = row[8] is DateTime date
                ? date.ToString("yyyy-MM-dd HH:mm:ss")
                : Convert.ToString(row[8]) ?? "infinity";

            var members = await _session.ExecuteWithParametersAsync(
                """
                select member.rolname
                from pg_auth_members m
                join pg_roles member on member.oid = m.roleid
                join pg_roles granted on granted.oid = m.member
                where granted.rolname = @p1
                order by member.rolname
                """,
                new object?[] { _originalName },
                DataSurf.Abstractions.SqlParameterStyle.Named,
                CancellationToken.None);
            _originalMembers = string.Join(", ", members.Rows.Select(static r => Convert.ToString(r[0])));
            _members.Text = _originalMembers;

            try
            {
                var comment = await _session.ExecuteWithParametersAsync(
                    "select shobj_description(oid, 'pg_authid') from pg_roles where rolname = @p1",
                    new object?[] { _originalName },
                    DataSurf.Abstractions.SqlParameterStyle.Named,
                    CancellationToken.None);
                _originalComment = comment.Rows.Count > 0 ? Convert.ToString(comment.Rows[0][0]) ?? string.Empty : string.Empty;
                _comment.Text = _originalComment;
            }
            catch (ProviderException)
            {
                // 没有读系统表注释的权限时依然允许改角色。
            }

            UpdatePreview();
        }
        catch (ProviderException ex)
        {
            _error.Text = ex.Message;
            _error.IsVisible = true;
        }
    }

    private void UpdatePreview()
    {
        if (_preview is null)
        {
            return;
        }

        _preview.Text = BuildSql();
    }

    private string BuildSql()
    {
        var name = Quote(_name.Text?.Trim() ?? string.Empty);
        var verb = _create ? "create role " : "alter role ";
        var ddl = verb + name + " with"
                  + (_login.IsChecked == true ? " login" : " nologin")
                  + (_superuser.IsChecked == true ? " superuser" : " nosuperuser")
                  + (_createDb.IsChecked == true ? " createdb" : " nocreatedb")
                  + (_createRole.IsChecked == true ? " createrole" : " nocreaterole")
                  + (_inherit.IsChecked == true ? " inherit" : " noinherit")
                  + (_replication.IsChecked == true ? " replication" : " noreplication")
                  + (_bypassRls.IsChecked == true ? " bypassrls" : " nobypassrls");

        if (!string.IsNullOrWhiteSpace(_password.Text))
        {
            ddl += " password " + Literal(_password.Text);
        }

        var limit = _connectionLimit.Text?.Trim();
        if (!string.IsNullOrWhiteSpace(limit))
        {
            ddl += " connection limit " + limit;
        }

        var valid = _validUntil.Text?.Trim();
        if (!string.IsNullOrWhiteSpace(valid))
        {
            ddl += " valid until " + Literal(valid);
        }

        ddl += ";";
        if (!_create && !string.IsNullOrWhiteSpace(_originalName)
            && !_originalName.Equals(_name.Text?.Trim(), StringComparison.Ordinal))
        {
            ddl = "alter role " + Quote(_originalName) + " rename to " + name + ";\n" + ddl;
        }

        var comment = _comment.Text?.Trim() ?? string.Empty;
        if (comment.Length > 0)
        {
            ddl += "\ncomment on role " + name + " is " + Literal(comment) + ";";
        }
        else if (!_create && _originalComment.Length > 0)
        {
            ddl += "\ncomment on role " + name + " is null;";
        }

        return ddl;
    }

    private async Task SubmitAsync()
    {
        if (_busy)
        {
            return;
        }

        _error.IsVisible = false;
        var name = _name.Text?.Trim() ?? string.Empty;
        if (name.Length == 0)
        {
            _error.Text = "角色名不能为空";
            _error.IsVisible = true;
            return;
        }

        _busy = true;
        _ok.IsEnabled = false;
        try
        {
            var sql = BuildSql();
            await _session.ExecuteAsync(sql, CancellationToken.None);

            var currentMembers = ParseMembers(_members.Text);
            if (!_create)
            {
                var old = ParseMembers(_originalMembers);
                foreach (var member in currentMembers.Except(old, StringComparer.OrdinalIgnoreCase))
                {
                    await _session.ExecuteAsync(
                        "grant " + Quote(member) + " to " + Quote(name),
                        CancellationToken.None);
                }

                foreach (var member in old.Except(currentMembers, StringComparer.OrdinalIgnoreCase))
                {
                    await _session.ExecuteAsync(
                        "revoke " + Quote(member) + " from " + Quote(name),
                        CancellationToken.None);
                }
            }

            Close(true);
        }
        catch (ProviderException ex)
        {
            _error.Text = ex.Message;
            _error.IsVisible = true;
        }
        finally
        {
            _busy = false;
            _ok.IsEnabled = true;
        }
    }

    private static string[] ParseMembers(string? text) =>
        (text ?? string.Empty)
            .Split(new[] { ',', '，', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

    private static string Quote(string identifier) =>
        "\"" + identifier.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";

    private static string Literal(string value) =>
        "'" + value.Replace("'", "''", StringComparison.Ordinal) + "'";

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && !_busy)
        {
            Close(false);
            e.Handled = true;
        }
    }
}
