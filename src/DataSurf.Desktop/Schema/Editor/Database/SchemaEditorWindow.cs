using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using AvaloniaEdit;
using DataSurf.Abstractions;
using AvaloniaGrid = Avalonia.Controls.Grid;

namespace DataSurf.Desktop.Schema.Editor.Database;
/// <summary>
/// DataGrip 的 Create / Modify Schema 对话框。
/// 模式本身只有名称、所有者和注释，预览与执行共用同一份 DDL。
/// </summary>
internal sealed class SchemaEditorWindow : Window
{
    private readonly IDbSession _session;
    private readonly bool _create;
    private readonly string? _originalName;
    private readonly Action<string>? _openInConsole;

    private readonly TextBox _name = new();
    private readonly ComboBox _owner = new();
    private readonly TextBox _comment = new();
    private readonly TextEditor _preview = new();
    private readonly TextBlock _error = new();
    private readonly Button _ok = new();
    private readonly TextBlock _headerTitle = new();

    private string _originalOwner = string.Empty;
    private string _originalComment = string.Empty;
    private bool _busy;

    private SchemaEditorWindow(
        IDbSession session,
        bool create,
        string? schema,
        Action<string>? openInConsole)
    {
        _session = session;
        _create = create;
        _originalName = schema;
        _openInConsole = openInConsole;

        Title = create ? "新建模式" : "修改模式";
        Width = 680;
        Height = 540;
        MinWidth = 620;
        MinHeight = 480;
        CanResize = true;
        Background = Palette.Background;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        _name.FontSize = 12;
        _name.Height = 28;
        _name.Padding = new Thickness(6, 0, 6, 0);
        _name.Text = schema ?? string.Empty;
        _name.TextChanged += (_, _) =>
        {
            _headerTitle.Text = string.IsNullOrWhiteSpace(_name.Text) ? "(未命名)" : _name.Text;
            UpdatePreview();
        };

        _owner.FontSize = 12;
        _owner.Height = 28;
        _owner.IsEditable = true;
        _owner.SelectionChanged += (_, _) => UpdatePreview();
        _owner.LostFocus += (_, _) => UpdatePreview();

        _comment.FontSize = 12;
        _comment.Height = 54;
        _comment.AcceptsReturn = true;
        _comment.TextWrapping = TextWrapping.Wrap;
        _comment.Padding = new Thickness(6, 4, 6, 4);
        _comment.TextChanged += (_, _) => UpdatePreview();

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
        _error.Margin = new Thickness(12, 0, 12, 0);
        _error.IsVisible = false;

        var root = new DockPanel { Background = Palette.Background };
        root.Children.Add(BuildFooter());
        root.Children.Add(BuildContent());
        Content = root;
        ClientSize = new Size(680, 540);
        KeyDown += OnKeyDown;
    }

    public static async Task<bool> ShowCreateAsync(
        Window owner,
        IDbSession session,
        Action<string>? openInConsole = null)
    {
        var window = new SchemaEditorWindow(session, true, null, openInConsole);
        await window.InitializeAsync();
        return await window.ShowDialog<bool>(owner);
    }

    public static async Task<bool> ShowModifyAsync(
        Window owner,
        IDbSession session,
        string schema,
        Action<string>? openInConsole = null)
    {
        var window = new SchemaEditorWindow(session, false, schema, openInConsole);
        await window.InitializeAsync();
        return await window.ShowDialog<bool>(owner);
    }

    internal static SchemaEditorWindow CreateForDebug(IDbSession session, bool create, string schema)
        => new(session, create, create ? null : schema, null);

    internal Task InitializeForDebugAsync() => InitializeAsync();

    internal void SetNameForDebug(string name)
    {
        _name.Text = name;
        _comment.Text = "DataSurf probe schema";
    }

    internal Task SubmitForDebugAsync() => SubmitAsync();

    private Control BuildContent()
    {
        _headerTitle.FontSize = 15;
        _headerTitle.FontWeight = FontWeight.SemiBold;
        _headerTitle.Text = _create ? "新建模式" : (_originalName ?? string.Empty);

        var header = new StackPanel
        {
            Margin = new Thickness(16, 12, 16, 10),
            Spacing = 2,
            Children =
            {
                _headerTitle,
                new TextBlock
                {
                    Text = _create ? "在当前数据库中创建模式" : "模式名称、所有者和注释",
                    FontSize = 11,
                    Foreground = Palette.Muted,
                },
            },
        };

        var form = new StackPanel
        {
            Spacing = 8,
            Margin = new Thickness(16, 0, 16, 12),
            Children =
            {
                Row("名称", _name),
                Row("所有者", _owner),
                Row("注释", _comment),
            },
        };

        var preview = new Border
        {
            Background = Palette.Surface,
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(0, 1, 0, 0),
            Child = new DockPanel
            {
                Children =
                {
                    new TextBlock
                    {
                        Text = "预览",
                        FontSize = 11,
                        Foreground = Palette.Muted,
                        Margin = new Thickness(12, 6, 0, 6),
                    },
                    _preview,
                },
            },
        };
        DockPanel.SetDock(((DockPanel)preview.Child!).Children[0], Dock.Top);

        var grid = new AvaloniaGrid
        {
            RowDefinitions = new RowDefinitions("Auto,Auto,*"),
            Children = { header, form, preview },
        };
        AvaloniaGrid.SetRow(header, 0);
        AvaloniaGrid.SetRow(form, 1);
        AvaloniaGrid.SetRow(preview, 2);
        return grid;
    }

    private Control BuildFooter()
    {
        var cancel = new Button { Content = "取消", IsCancel = true, MinWidth = 88 };
        cancel.Click += (_, _) => Close(false);

        var console = new Button { Content = "在控制台打开", MinWidth = 112 };
        console.Click += (_, _) =>
        {
            var statements = BuildStatements();
            if (statements.Count > 0)
            {
                _openInConsole?.Invoke(string.Join(Environment.NewLine + Environment.NewLine, statements));
            }
        };

        _ok.Content = _create ? "创建" : "保存";
        _ok.IsDefault = true;
        _ok.MinWidth = 88;
        _ok.Click += async (_, _) => await SubmitAsync();

        var right = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Children = { console, cancel, _ok },
        };
        var footer = new DockPanel
        {
            Height = 52,
            Background = Palette.Surface,
            LastChildFill = false,
        };
        DockPanel.SetDock(_error, Dock.Left);
        footer.Children.Add(_error);
        DockPanel.SetDock(right, Dock.Right);
        footer.Children.Add(right);
        var border = new Border
        {
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(0, 1, 0, 0),
            Child = footer,
        };
        DockPanel.SetDock(border, Dock.Bottom);
        return border;
    }

    private async Task InitializeAsync()
    {
        try
        {
            var owners = await _session.ExecuteAsync(
                "select rolname from pg_roles order by rolname",
                CancellationToken.None);
            _owner.ItemsSource = owners.Rows
                .Select(static row => row[0]?.ToString() ?? string.Empty)
                .Where(static name => name.Length > 0)
                .ToArray();
        }
        catch (ProviderException)
        {
            // 没有权限读角色列表时仍允许手工输入所有者。
        }

        if (_create)
        {
            try
            {
                var user = await _session.ExecuteAsync("select current_user", CancellationToken.None);
                if (user.Rows.Count > 0)
                {
                    _owner.Text = Text(user.Rows[0][0]);
                }
            }
            catch (ProviderException)
            {
                // 取不到当前用户时仍允许手工填写所有者。
            }

            UpdatePreview();
            _name.Focus();
            return;
        }

        try
        {
            var result = await _session.ExecuteWithParametersAsync(
                """
                select pg_get_userbyid(n.nspowner),
                       coalesce(obj_description(n.oid, 'pg_namespace'), '')
                from pg_namespace n
                where n.nspname = @p1
                """,
                new object?[] { _originalName },
                SqlParameterStyle.Named,
                CancellationToken.None);

            if (result.Rows.Count == 0)
            {
                ShowError("模式不存在或无权查看：" + _originalName);
                _ok.IsEnabled = false;
                return;
            }

            _originalOwner = Text(result.Rows[0][0]);
            _originalComment = Text(result.Rows[0][1]);
            _owner.SelectedItem = _originalOwner;
            _owner.Text = _originalOwner;
            _comment.Text = _originalComment;
            UpdatePreview();
        }
        catch (Exception ex)
        {
            ShowError("读取模式失败：" + ex.Message);
            _ok.IsEnabled = false;
        }
    }

    private async Task SubmitAsync()
    {
        if (_busy)
        {
            return;
        }

        var statements = BuildStatements();
        if (statements.Count == 0)
        {
            ShowError("名称不能为空");
            return;
        }

        _busy = true;
        _ok.IsEnabled = false;
        _error.IsVisible = false;
        try
        {
            var began = false;
            try
            {
                await _session.BeginAsync(CancellationToken.None);
                began = true;
            }
            catch (ProviderException)
            {
                // 单语句 provider 直接执行。
            }

            try
            {
                foreach (var statement in statements)
                {
                    await _session.ExecuteAsync(statement, CancellationToken.None);
                }

                if (began)
                {
                    await _session.CommitAsync(CancellationToken.None);
                }
            }
            catch
            {
                if (began)
                {
                    try
                    {
                        await _session.RollbackAsync(CancellationToken.None);
                    }
                    catch (Exception)
                    {
                        // 回滚失败不能掩盖原始错误。
                    }
                }

                throw;
            }

            Close(true);
        }
        catch (Exception ex)
        {
            ShowError("执行失败：" + ex.Message);
        }
        finally
        {
            _busy = false;
            _ok.IsEnabled = true;
        }
    }

    private List<string> BuildStatements()
    {
        var statements = new List<string>();
        var name = (_name.Text ?? string.Empty).Trim();
        if (name.Length == 0)
        {
            return statements;
        }

        var owner = (_owner.Text ?? string.Empty).Trim();
        var comment = (_comment.Text ?? string.Empty).Trim();
        if (_create)
        {
            statements.Add("create schema " + Quote(name)
                           + (owner.Length > 0 ? " authorization " + Quote(owner) : string.Empty)
                           + ";");
            if (comment.Length > 0)
            {
                statements.Add("comment on schema " + Quote(name) + " is " + Literal(comment) + ";");
            }

            return statements;
        }

        if (!name.Equals(_originalName, StringComparison.Ordinal))
        {
            statements.Add("alter schema " + Quote(_originalName!) + " rename to " + Quote(name) + ";");
        }

        if (owner.Length > 0 && !owner.Equals(_originalOwner, StringComparison.Ordinal))
        {
            statements.Add("alter schema " + Quote(name) + " owner to " + Quote(owner) + ";");
        }

        if (!comment.Equals(_originalComment, StringComparison.Ordinal))
        {
            statements.Add("comment on schema " + Quote(name) + " is " + Literal(comment) + ";");
        }

        return statements;
    }

    private void UpdatePreview()
    {
        var statements = BuildStatements();
        _preview.Text = statements.Count == 0
            ? string.Empty
            : string.Join(Environment.NewLine + Environment.NewLine, statements);
        if (statements.Count > 0)
        {
            _error.IsVisible = false;
            _ok.IsEnabled = true;
        }
    }

    private void ShowError(string message)
    {
        _error.Text = message;
        _error.IsVisible = true;
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Close(false);
            e.Handled = true;
        }
        else if (e.Key == Key.Enter && e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            _ = SubmitAsync();
            e.Handled = true;
        }
    }

    private static Control Row(string label, Control control)
    {
        var grid = new AvaloniaGrid
        {
            ColumnDefinitions = new ColumnDefinitions("110,*"),
            Children =
            {
                new TextBlock
                {
                    Text = label,
                    FontSize = 12,
                    Foreground = Palette.Muted,
                    VerticalAlignment = label == "注释" ? VerticalAlignment.Top : VerticalAlignment.Center,
                    Margin = label == "注释" ? new Thickness(0, 6, 0, 0) : default,
                },
                control,
            },
        };
        AvaloniaGrid.SetColumn(control, 1);
        return grid;
    }

    private static string Text(object? value) =>
        value is null or DBNull ? string.Empty : Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;

    private static string Quote(string identifier) =>
        "\"" + identifier.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";

    private static string Literal(string value) =>
        value.Length == 0 ? "null" : "'" + value.Replace("'", "''", StringComparison.Ordinal) + "'";
}
