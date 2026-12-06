using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using AvaloniaEdit;
using DataSurf.Abstractions;
using AvaloniaGrid = Avalonia.Controls.Grid;

namespace DataSurf.Desktop.Schema.Editor.Routine;
/// <summary>
/// DataGrip 的 Create / Modify Sequence 对话框。
/// 序列没有列，属性就是增量、最小/最大值、起始值、缓存和循环；
/// 预览与执行共用同一份 DDL。
/// </summary>
internal sealed class SequenceEditorWindow : Window
{
    private readonly IDbSession _session;
    private readonly bool _create;
    private readonly string _schema;
    private readonly string? _originalName;
    private readonly Action<string>? _openInConsole;

    private readonly TextBox _name = new();
    private readonly TextBox _comment = new();
    private readonly ComboBox _owner = new();
    private readonly TextBox _start = new();
    private readonly TextBox _increment = new();
    private readonly TextBox _minimum = new();
    private readonly TextBox _maximum = new();
    private readonly TextBox _cache = new();
    private readonly CheckBox _cycle = new() { Content = "循环" };
    private readonly TextEditor _preview = new();
    private readonly TextBlock _error = new();
    private readonly Button _ok = new();
    private readonly TextBlock _headerTitle = new();

    private AvaloniaGrid _body = null!;
    private GridSplitter _splitter = null!;
    private Border _previewPanel = null!;
    private string _originalOwner = string.Empty;
    private string _originalComment = string.Empty;
    private string _originalStart = string.Empty;
    private string _originalIncrement = string.Empty;
    private string _originalMinimum = string.Empty;
    private string _originalMaximum = string.Empty;
    private string _originalCache = string.Empty;
    private bool _originalCycle;
    private bool _previewVisible = true;
    private bool _busy;

    private SequenceEditorWindow(
        IDbSession session,
        bool create,
        string schema,
        string? sequence,
        Action<string>? openInConsole)
    {
        _session = session;
        _create = create;
        _schema = string.IsNullOrWhiteSpace(schema) ? "public" : schema;
        _originalName = sequence;
        _openInConsole = openInConsole;

        Title = create ? "新建序列" : "修改序列";
        Width = 760;
        Height = 620;
        MinWidth = 700;
        MinHeight = 540;
        CanResize = true;
        Background = Palette.Background;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        ConfigureText(_name, false);
        _name.Text = sequence ?? string.Empty;
        _name.TextChanged += (_, _) =>
        {
            _headerTitle.Text = string.IsNullOrWhiteSpace(_name.Text) ? "(未命名)" : _name.Text;
            UpdatePreview();
        };

        ConfigureText(_comment, true);
        _comment.TextChanged += (_, _) => UpdatePreview();

        _owner.FontSize = 12;
        _owner.Height = 28;
        _owner.IsEditable = true;
        _owner.SelectionChanged += (_, _) => UpdatePreview();
        _owner.LostFocus += (_, _) => UpdatePreview();

        _start.Text = "1";
        _increment.Text = "1";
        _minimum.Text = "1";
        _maximum.Text = "9223372036854775807";
        _cache.Text = "1";
        foreach (var box in new[] { _start, _increment, _minimum, _maximum, _cache })
        {
            ConfigureText(box, false);
            box.TextChanged += (_, _) => UpdatePreview();
        }

        _cycle.FontSize = 12;
        _cycle.IsCheckedChanged += (_, _) => UpdatePreview();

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
        ClientSize = new Size(760, 620);
        KeyDown += OnKeyDown;
    }

    public static async Task<bool> ShowCreateAsync(
        Window owner,
        IDbSession session,
        string schema,
        Action<string>? openInConsole = null)
    {
        var window = new SequenceEditorWindow(session, true, schema, null, openInConsole);
        await window.InitializeAsync();
        return await window.ShowDialog<bool>(owner);
    }

    public static async Task<bool> ShowModifyAsync(
        Window owner,
        IDbSession session,
        string schema,
        string sequence,
        Action<string>? openInConsole = null)
    {
        var window = new SequenceEditorWindow(session, false, schema, sequence, openInConsole);
        await window.InitializeAsync();
        return await window.ShowDialog<bool>(owner);
    }

    internal static SequenceEditorWindow CreateForDebug(
        IDbSession session,
        bool create,
        string schema,
        string sequence)
        => new(session, create, schema, create ? null : sequence, null);

    internal Task InitializeForDebugAsync() => InitializeAsync();

    internal Task SubmitForDebugAsync() => SubmitAsync();

    internal void SeedSampleForDebug()
    {
        _name.Text = "order_id_seq";
        _comment.Text = "订单号序列";
        _start.Text = "1000";
        _increment.Text = "1";
        _minimum.Text = "1000";
        _maximum.Text = "999999999";
        _cache.Text = "20";
        _cycle.IsChecked = false;
        UpdatePreview();
    }

    private Control BuildContent()
    {
        _headerTitle.FontSize = 15;
        _headerTitle.FontWeight = FontWeight.SemiBold;
        var header = new StackPanel
        {
            Margin = new Thickness(16, 12, 16, 10),
            Spacing = 2,
            Children =
            {
                _headerTitle,
                new TextBlock
                {
                    Text = _create ? "在当前 schema 中创建序列" : _schema + " 中的序列属性",
                    FontSize = 11,
                    Foreground = Palette.Muted,
                },
            },
        };

        var form = new StackPanel
        {
            Spacing = 8,
            Margin = new Thickness(16, 10, 16, 12),
            Children =
            {
                Row("名称", _name),
                Row("注释", _comment),
                Row("所有者", _owner),
                new Border { Height = 1, Background = Palette.Border, Margin = new Thickness(0, 4) },
                Row("起始值", _start),
                Row("增量", _increment),
                Row("最小值", _minimum),
                Row("最大值", _maximum),
                Row("缓存", _cache),
                new AvaloniaGrid
                {
                    ColumnDefinitions = new ColumnDefinitions("150,*"),
                    Children = { _cycle },
                },
            },
        };
        AvaloniaGrid.SetColumn(_cycle, 1);

        _previewPanel = new Border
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
        DockPanel.SetDock(((DockPanel)_previewPanel.Child!).Children[0], Dock.Top);

        _splitter = new GridSplitter
        {
            Height = 1,
            Background = Palette.Border,
            ResizeDirection = GridResizeDirection.Rows,
        };
        _body = new AvaloniaGrid
        {
            RowDefinitions = new RowDefinitions("Auto,11*,Auto,6*"),
            Children =
            {
                header,
                new ScrollViewer { Content = form },
                _splitter,
                _previewPanel,
            },
        };
        AvaloniaGrid.SetRow(header, 0);
        AvaloniaGrid.SetRow((Control)_body.Children[1], 1);
        AvaloniaGrid.SetRow(_splitter, 2);
        AvaloniaGrid.SetRow(_previewPanel, 3);
        return _body;
    }

    private Control BuildFooter()
    {
        var cancel = new Button { Content = "取消", IsCancel = true, MinWidth = 88 };
        cancel.Click += (_, _) => Close(false);

        var console = new Button { Content = "在控制台打开", MinWidth = 112 };
        console.Click += (_, _) =>
        {
            _openInConsole?.Invoke(BuildStatements().Count == 0 ? string.Empty : string.Join(Environment.NewLine + Environment.NewLine, BuildStatements()));
        };

        var toggle = new Button { Content = "隐藏预览", MinWidth = 88 };
        toggle.Click += (_, _) =>
        {
            _previewVisible = !_previewVisible;
            _previewPanel.IsVisible = _previewVisible;
            _splitter.IsVisible = _previewVisible;
            toggle.Content = _previewVisible ? "隐藏预览" : "显示预览";
        };

        _ok.Content = _create ? "创建" : "保存";
        _ok.IsDefault = true;
        _ok.MinWidth = 88;
        _ok.Click += async (_, _) => await SubmitAsync();

        var right = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Children = { toggle, console, cancel, _ok },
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
            _owner.ItemsSource = owners.Rows.Select(static row => row[0]?.ToString() ?? string.Empty).Where(static name => name.Length > 0).ToArray();
        }
        catch (ProviderException)
        {
            // 没有权限读角色列表时仍允许手工输入所有者。
        }

        if (_create)
        {
            _originalOwner = string.Empty;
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
                select s.seqstart::text, s.seqincrement::text, s.seqmin::text, s.seqmax::text,
                       s.seqcache::text, s.seqcycle,
                       pg_get_userbyid(c.relowner),
                       coalesce(obj_description(c.oid, 'pg_class'), '')
                from pg_sequence s
                join pg_class c on c.oid = s.seqrelid
                join pg_namespace n on n.oid = c.relnamespace
                where n.nspname = @p1 and c.relname = @p2
                """,
                new object?[] { _schema, _originalName },
                SqlParameterStyle.Named,
                CancellationToken.None);

            if (result.Rows.Count == 0)
            {
                ShowError("序列不存在或无权查看：" + _schema + "." + _originalName);
                _ok.IsEnabled = false;
                return;
            }

            var row = result.Rows[0];
            _originalStart = Text(row[0]);
            _originalIncrement = Text(row[1]);
            _originalMinimum = Text(row[2]);
            _originalMaximum = Text(row[3]);
            _originalCache = Text(row[4]);
            _originalCycle = row[5] is true;
            _originalOwner = Text(row[6]);
            _originalComment = Text(row[7]);

            _start.Text = _originalStart;
            _increment.Text = _originalIncrement;
            _minimum.Text = _originalMinimum;
            _maximum.Text = _originalMaximum;
            _cache.Text = _originalCache;
            _cycle.IsChecked = _originalCycle;
            _owner.SelectedItem = _originalOwner;
            _owner.Text = _originalOwner;
            _comment.Text = _originalComment;
            UpdatePreview();
        }
        catch (Exception ex)
        {
            ShowError("读取序列失败：" + ex.Message);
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
            ShowError(_error.Text ?? "没有可执行的变更");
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

        if (!TryNumber(_start, "起始值", out var start)
            || !TryNumber(_increment, "增量", out var increment)
            || !TryNumber(_minimum, "最小值", out var minimum)
            || !TryNumber(_maximum, "最大值", out var maximum)
            || !TryNumber(_cache, "缓存", out var cache))
        {
            return statements;
        }

        if (increment == 0)
        {
            _error.Text = "增量不能为 0";
            _error.IsVisible = true;
            return statements;
        }

        if (cache <= 0)
        {
            _error.Text = "缓存必须是正整数";
            _error.IsVisible = true;
            return statements;
        }

        if (minimum >= maximum)
        {
            _error.Text = "最小值必须小于最大值";
            _error.IsVisible = true;
            return statements;
        }

        if (start < minimum || start > maximum)
        {
            _error.Text = "起始值必须落在最小值和最大值之间";
            _error.IsVisible = true;
            return statements;
        }

        var qualified = QName(_schema, name);
        if (_create)
        {
            statements.Add(
                "create sequence " + qualified
                + " increment by " + increment.ToString(CultureInfo.InvariantCulture)
                + " minvalue " + minimum.ToString(CultureInfo.InvariantCulture)
                + " maxvalue " + maximum.ToString(CultureInfo.InvariantCulture)
                + " start with " + start.ToString(CultureInfo.InvariantCulture)
                + " cache " + cache.ToString(CultureInfo.InvariantCulture)
                + (_cycle.IsChecked == true ? " cycle" : " no cycle")
                + ";");
        }
        else
        {
            var oldQualified = QName(_schema, _originalName!);
            if (!name.Equals(_originalName, StringComparison.Ordinal))
            {
                statements.Add("alter sequence " + oldQualified + " rename to " + Quote(name) + ";");
            }

            statements.Add(
                "alter sequence " + qualified
                + " increment by " + increment.ToString(CultureInfo.InvariantCulture)
                + " minvalue " + minimum.ToString(CultureInfo.InvariantCulture)
                + " maxvalue " + maximum.ToString(CultureInfo.InvariantCulture)
                + " start with " + start.ToString(CultureInfo.InvariantCulture)
                + " cache " + cache.ToString(CultureInfo.InvariantCulture)
                + (_cycle.IsChecked == true ? " cycle" : " no cycle")
                + ";");
        }

        var owner = (_owner.Text ?? string.Empty).Trim();
        if (owner.Length > 0 && !owner.Equals(_originalOwner, StringComparison.Ordinal))
        {
            statements.Add("alter sequence " + qualified + " owner to " + Quote(owner) + ";");
        }

        var comment = (_comment.Text ?? string.Empty).Trim();
        if (!comment.Equals(_originalComment, StringComparison.Ordinal))
        {
            statements.Add("comment on sequence " + qualified + " is " + Literal(comment) + ";");
        }

        return statements;
    }

    private void UpdatePreview()
    {
        var statements = BuildStatements();
        _preview.Text = statements.Count == 0 ? string.Empty : string.Join(Environment.NewLine + Environment.NewLine, statements);
        if (statements.Count > 0)
        {
            _error.IsVisible = false;
            _ok.IsEnabled = true;
        }
    }

    private bool TryNumber(TextBox box, string label, out long value)
    {
        if (long.TryParse((box.Text ?? string.Empty).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
        {
            return true;
        }

        _error.Text = label + "必须是整数";
        _error.IsVisible = true;
        return false;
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

    private static void ConfigureText(TextBox box, bool multiline)
    {
        box.FontSize = 12;
        box.Height = multiline ? 54 : 28;
        box.MinHeight = box.Height;
        box.Padding = new Thickness(6, multiline ? 4 : 0, 6, 0);
        box.AcceptsReturn = multiline;
        box.TextWrapping = multiline ? TextWrapping.Wrap : TextWrapping.NoWrap;
        box.HorizontalAlignment = HorizontalAlignment.Stretch;
    }

    private static Control Row(string label, Control control)
    {
        var grid = new AvaloniaGrid
        {
            ColumnDefinitions = new ColumnDefinitions("150,*"),
            Children =
            {
                new TextBlock
                {
                    Text = label,
                    FontSize = 12,
                    Foreground = Palette.Muted,
                    VerticalAlignment = VerticalAlignment.Center,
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

    private static string QName(string schema, string name) => Quote(schema) + "." + Quote(name);

    private static string Literal(string value) =>
        value.Length == 0 ? "null" : "'" + value.Replace("'", "''", StringComparison.Ordinal) + "'";
}
