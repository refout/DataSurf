using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using AvaloniaEdit;
using DataSurf.Abstractions;

namespace DataSurf.Desktop.Schema.Editor.Routine;
/// <summary>
/// 枚举、复合、范围和域编辑器。PostgreSQL 不允许改类型种类，
/// 修改枚举只能追加值；域可以通过 ALTER DOMAIN 改默认值、非空和约束。
/// </summary>
internal sealed class TypeEditorWindow : Window
{
    private readonly IDbSession _session;
    private readonly bool _create;
    private readonly string _schema;
    private readonly string? _originalName;
    private readonly Action<string>? _openInConsole;

    private readonly ComboBox _kind = new()
    {
        ItemsSource = new[] { "枚举", "复合", "范围", "域" },
        SelectedIndex = 0,
        FontSize = 12,
    };
    private readonly TextBox _name = new();
    private readonly TextBox _comment = new();
    private readonly TextBox _enumLabels = new()
    {
        AcceptsReturn = true,
        Height = 120,
        FontFamily = FontFamily.Parse(Palette.MonoFont),
        PlaceholderText = "每行一个枚举值",
    };
    private readonly TextBox _attributes = new()
    {
        AcceptsReturn = true,
        Height = 120,
        FontFamily = FontFamily.Parse(Palette.MonoFont),
        PlaceholderText = "每行一个属性：name type",
    };
    private readonly TextBox _rangeSubtype = new() { PlaceholderText = "例如 numeric(10,2)" };
    private readonly TextBox _domainBase = new() { PlaceholderText = "例如 varchar(50) 或 int4" };
    private readonly TextBox _domainDefault = new() { PlaceholderText = "默认值，可留空" };
    private readonly TextBox _domainConstraints = new()
    {
        AcceptsReturn = true,
        Height = 90,
        FontFamily = FontFamily.Parse(Palette.MonoFont),
        PlaceholderText = "每行：constraint_name check (...)（可留空）",
    };
    private readonly CheckBox _domainNotNull = new() { Content = "NOT NULL" };
    private readonly TextEditor _preview = new();
    private readonly TextBlock _error = new();
    private readonly TextBlock _headerTitle = new() { FontSize = 15, FontWeight = FontWeight.SemiBold };
    private readonly Button _ok = new() { Content = "创建", MinWidth = 88, IsDefault = true };

    private StackPanel _enumPanel = null!;
    private StackPanel _compositePanel = null!;
    private StackPanel _rangePanel = null!;
    private StackPanel _domainPanel = null!;
    private string _originalKind = "type";
    private string _originalBase = string.Empty;
    private string _originalDefault = string.Empty;
    private string _originalConstraints = string.Empty;
    private bool _originalNotNull;
    private string _originalComment = string.Empty;
    private string _originalEnumLabels = string.Empty;
    private string _originalAttributes = string.Empty;
    private bool _busy;

    private TypeEditorWindow(
        IDbSession session,
        bool create,
        string schema,
        string? name,
        string kind,
        Action<string>? openInConsole)
    {
        _session = session;
        _create = create;
        _schema = string.IsNullOrWhiteSpace(schema) ? "public" : schema;
        _originalName = name;
        _openInConsole = openInConsole;

        Title = create ? "新建类型" : "修改类型";
        Width = 740;
        Height = 680;
        MinWidth = 680;
        MinHeight = 540;
        CanResize = true;
        Background = Palette.Background;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        _kind.SelectedIndex = kind switch
        {
            "domain" => 3,
            "composite" => 1,
            "range" => 2,
            _ => 0,
        };
        _kind.SelectionChanged += (_, _) =>
        {
            UpdateKindVisibility();
            UpdatePreview();
        };

        _name.Text = name ?? string.Empty;
        _name.PlaceholderText = "类型名";
        _name.TextChanged += (_, _) =>
        {
            _headerTitle.Text = string.IsNullOrWhiteSpace(_name.Text) ? "(未命名类型)" : _name.Text;
            UpdatePreview();
        };
        _comment.PlaceholderText = "注释";
        foreach (var box in new[]
                 {
                     _comment, _enumLabels, _attributes, _rangeSubtype,
                     _domainBase, _domainDefault, _domainConstraints,
                 })
        {
            box.TextChanged += (_, _) => UpdatePreview();
        }

        _domainNotNull.IsCheckedChanged += (_, _) => UpdatePreview();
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
        var open = new Button { Content = "在控制台打开", MinWidth = 100 };
        open.Click += (_, _) =>
        {
            var sql = BuildSql();
            if (!string.IsNullOrWhiteSpace(sql))
            {
                _openInConsole?.Invoke(sql);
                Close(false);
            }
        };

        var footerButtons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Children = { open, cancel, _ok },
        };
        var footer = new DockPanel { Margin = new Thickness(16, 10, 16, 14) };
        DockPanel.SetDock(footerButtons, Dock.Right);
        footer.Children.Add(footerButtons);
        footer.Children.Add(_error);

        var root = new DockPanel { Background = Palette.Background };
        var footerBorder = new Border
        {
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(0, 1, 0, 0),
            Background = Palette.SurfaceAlt,
            Child = footer,
        };
        DockPanel.SetDock(footerBorder, Dock.Bottom);
        root.Children.Add(footerBorder);
        root.Children.Add(BuildContent());
        Content = root;
        ClientSize = new Size(740, 680);
        KeyDown += OnKeyDown;

        _headerTitle.Text = create ? "新建类型" : "修改类型：" + name;
        UpdateKindVisibility();
    }

    public static async Task<bool> ShowCreateAsync(
        Window owner,
        IDbSession session,
        string schema,
        string kind,
        Action<string>? openInConsole = null)
    {
        var window = new TypeEditorWindow(session, true, schema, null, kind, openInConsole);
        window.UpdatePreview();
        return await window.ShowDialog<bool>(owner);
    }

    public static async Task<bool> ShowModifyAsync(
        Window owner,
        IDbSession session,
        string schema,
        string name,
        string kind,
        Action<string>? openInConsole = null)
    {
        var window = new TypeEditorWindow(session, false, schema, name, kind, openInConsole);
        await window.InitializeAsync();
        return await window.ShowDialog<bool>(owner);
    }

    internal static TypeEditorWindow CreateForDebug(
        IDbSession session,
        bool create,
        string schema,
        string? name,
        string kind) => new(session, create, schema, name, kind, null);

    internal Task InitializeForDebugAsync() => InitializeAsync();

    internal Task SubmitForDebugAsync() => SubmitAsync();

    internal void SeedSampleForDebug()
    {
        _kind.SelectedIndex = 0;
        _name.Text = "ds_mood";
        _enumLabels.Text = "happy\nnormal\nsad";
        _comment.Text = "DataSurf 枚举验证";
        UpdatePreview();
    }

    internal void SeedDomainForDebug()
    {
        _kind.SelectedIndex = 3;
        _name.Text = "ds_positive";
        _domainBase.Text = "int4";
        _domainDefault.Text = "1";
        _domainNotNull.IsChecked = true;
        _domainConstraints.Text = "ds_positive_check CHECK (VALUE > 0)";
        _comment.Text = "DataSurf 域验证";
        UpdatePreview();
    }

    private Control BuildContent()
    {
        var header = new StackPanel
        {
            Margin = new Thickness(16, 14, 16, 8),
            Children =
            {
                _headerTitle,
                new TextBlock
                {
                    Text = "类型和域保存在当前模式的 pg_type 中。",
                    FontSize = 11,
                    Foreground = Palette.Muted,
                    Margin = new Thickness(0, 2, 0, 0),
                },
            },
        };

        _enumPanel = Panel("枚举值", _enumLabels);
        _compositePanel = Panel("属性", _attributes);
        _rangePanel = Panel("子类型", _rangeSubtype);
        _domainPanel = new StackPanel
        {
            Spacing = 8,
            Children =
            {
                Panel("基础类型", _domainBase),
                Panel("默认值", _domainDefault),
                _domainNotNull,
                Panel("约束", _domainConstraints),
            },
        };

        var form = new StackPanel
        {
            Spacing = 8,
            Margin = new Thickness(16, 0, 16, 0),
            Children =
            {
                Panel("种类", _kind),
                Panel("名称", _name),
                _enumPanel,
                _compositePanel,
                _rangePanel,
                _domainPanel,
                Panel("注释", _comment),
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
            MinHeight = 150,
        };

        var body = new StackPanel { Children = { form, previewLabel, previewHost } };
        var scroll = new ScrollViewer
        {
            Content = body,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
        };
        var root = new DockPanel();
        DockPanel.SetDock(header, Dock.Top);
        root.Children.Add(header);
        root.Children.Add(scroll);
        return root;
    }

    private static StackPanel Panel(string label, Control field) => new()
    {
        Spacing = 3,
        Children =
        {
            new TextBlock { Text = label, FontSize = 11, Foreground = Palette.Muted },
            field,
        },
    };

    private void UpdateKindVisibility()
    {
        if (_enumPanel is null)
        {
            return;
        }

        var index = _kind.SelectedIndex;
        _enumPanel.IsVisible = index == 0;
        _compositePanel.IsVisible = index == 1;
        _rangePanel.IsVisible = index == 2;
        _domainPanel.IsVisible = index == 3;
        _kind.IsEnabled = _create;
        _ok.Content = _create ? "创建" : index == 0 ? "追加枚举值" : "保存";
    }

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
                select t.typtype,
                       format_type(t.typbasetype, t.typtypmod),
                       t.typdefault,
                       t.typnotnull,
                       obj_description(t.oid, 'pg_type'),
                       (select string_agg(e.enumlabel, E'\n' order by e.enumsortorder)
                        from pg_enum e where e.enumtypid = t.oid),
                       (select string_agg(quote_ident(a.attname) || ' ' || format_type(a.atttypid, a.atttypmod), E'\n' order by a.attnum)
                        from pg_attribute a where a.attrelid = t.typrelid and a.attnum > 0 and not a.attisdropped),
                       (select format_type(r.rngsubtype, null) from pg_range r where r.rngtypid = t.oid),
                       (select string_agg(quote_ident(con.conname) || ' ' || pg_get_constraintdef(con.oid, true), E'\n' order by con.conname)
                        from pg_constraint con where con.contypid = t.oid)
                from pg_type t
                join pg_namespace n on n.oid = t.typnamespace
                left join pg_class c on c.oid = t.typrelid
                where n.nspname = @p1 and t.typname = @p2
                  and (t.typtype in ('e', 'd', 'r') or (t.typtype = 'c' and c.relkind = 'c'))
                """,
                new object?[] { _schema, _originalName },
                DataSurf.Abstractions.SqlParameterStyle.Named,
                CancellationToken.None);
            if (result.Rows.Count == 0)
            {
                throw new ProviderException(ProviderErrorKind.Unknown, "类型不存在：" + _originalName);
            }

            var row = result.Rows[0];
            var typeKind = Convert.ToString(row[0]) ?? "e";
            _originalKind = typeKind switch
            {
                "d" => "domain",
                "c" => "composite",
                "r" => "range",
                _ => "type",
            };
            _kind.SelectedIndex = typeKind switch
            {
                "d" => 3,
                "c" => 1,
                "r" => 2,
                _ => 0,
            };
            _originalBase = Convert.ToString(row[1]) ?? string.Empty;
            _originalDefault = row[2] is null ? string.Empty : Convert.ToString(row[2]) ?? string.Empty;
            _originalNotNull = Convert.ToBoolean(row[3]);
            _originalComment = row[4] is null ? string.Empty : Convert.ToString(row[4]) ?? string.Empty;
            _comment.Text = _originalComment;

            if (typeKind == "e")
            {
                _originalEnumLabels = row[5] is null ? string.Empty : Convert.ToString(row[5]) ?? string.Empty;
                _enumLabels.Text = _originalEnumLabels;
            }
            else if (typeKind == "c")
            {
                _originalAttributes = row[6] is null ? string.Empty : Convert.ToString(row[6]) ?? string.Empty;
                _attributes.Text = _originalAttributes;
            }
            else if (typeKind == "r")
            {
                _rangeSubtype.Text = row[7] is null ? string.Empty : Convert.ToString(row[7]);
            }
            else if (typeKind == "d")
            {
                _domainBase.Text = _originalBase;
                _domainDefault.Text = _originalDefault;
                _domainNotNull.IsChecked = _originalNotNull;
                _originalConstraints = row[8] is null ? string.Empty : Convert.ToString(row[8]) ?? string.Empty;
                _domainConstraints.Text = _originalConstraints;
            }

            _kind.IsEnabled = _create;
            UpdateKindVisibility();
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
        if (_preview is not null)
        {
            _preview.Text = BuildSql();
        }
    }

    private string BuildSql()
    {
        var name = _name.Text?.Trim() ?? string.Empty;
        if (name.Length == 0)
        {
            return "-- 填写类型名后生成 DDL";
        }

        var full = Quote(_schema) + "." + Quote(name);
        var index = _kind.SelectedIndex;
        var lines = new List<string>();

        var renamed = !_create && !string.IsNullOrWhiteSpace(_originalName)
                      && !_originalName.Equals(name, StringComparison.Ordinal);
        if (renamed)
        {
            var objectKeyword = _originalKind == "domain" ? "domain" : "type";
            lines.Add("alter " + objectKeyword + " " + Quote(_schema) + "." + Quote(_originalName!)
                      + " rename to " + Quote(name) + ";");
        }

        if (_create)
        {
            switch (index)
            {
                case 0:
                    lines.Add("create type " + full + " as enum ("
                              + string.Join(", ", ParseLines(_enumLabels.Text).Select(Literal)) + ");");
                    break;
                case 1:
                    lines.Add("create type " + full + " as (\n    "
                              + string.Join(",\n    ", AttributesInstance()) + "\n);");
                    break;
                case 2:
                    lines.Add("create type " + full + " as range (subtype = "
                              + (_rangeSubtype.Text?.Trim() ?? "text") + ");");
                    break;
                case 3:
                    lines.Add(BuildCreateDomain(full));
                    break;
            }
        }
        else if (_originalKind == "type")
        {
            var current = ParseLines(_enumLabels.Text);
            var old = ParseLines(_originalEnumLabels);
            foreach (var value in current.Where(item => !old.Contains(item, StringComparer.Ordinal)))
            {
                lines.Add("alter type " + full + " add value " + Literal(value) + ";");
            }

            if (current.Length < old.Length)
            {
                return "-- PostgreSQL 不支持删除枚举值；请保留原有值或重建类型。";
            }
        }
        else if (_originalKind == "composite")
        {
            var current = ParseAttributes(_attributes.Text);
            var old = ParseAttributes(_originalAttributes);
            foreach (var attribute in old.Keys.Where(item => !current.ContainsKey(item)))
            {
                lines.Add("alter type " + full + " drop attribute " + Quote(attribute) + ";");
            }

            foreach (var (attribute, attributeType) in current)
            {
                if (!old.TryGetValue(attribute, out var previousType))
                {
                    lines.Add("alter type " + full + " add attribute " + Quote(attribute)
                              + " " + attributeType + ";");
                }
                else if (!previousType.Equals(attributeType, StringComparison.OrdinalIgnoreCase))
                {
                    lines.Add("alter type " + full + " alter attribute " + Quote(attribute)
                              + " set data type " + attributeType + ";");
                }
            }
        }
        else if (_originalKind == "domain")
        {
            var baseType = _domainBase.Text?.Trim() ?? string.Empty;
            if (!baseType.Equals(_originalBase, StringComparison.OrdinalIgnoreCase))
            {
                return "-- PostgreSQL 不支持修改域的基础类型；请新建域后迁移。";
            }

            var currentDefault = _domainDefault.Text?.Trim() ?? string.Empty;
            if (!currentDefault.Equals(_originalDefault, StringComparison.Ordinal))
            {
                lines.Add(currentDefault.Length == 0
                    ? "alter domain " + full + " drop default;"
                    : "alter domain " + full + " set default " + currentDefault + ";");
            }

            if ((_domainNotNull.IsChecked == true) != _originalNotNull)
            {
                lines.Add("alter domain " + full
                          + (_domainNotNull.IsChecked == true ? " set not null;" : " drop not null;"));
            }

            var currentConstraints = ParseLines(_domainConstraints.Text);
            var oldConstraints = ParseLines(_originalConstraints);
            foreach (var constraint in oldConstraints.Except(currentConstraints, StringComparer.Ordinal))
            {
                var constraintName = constraint.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries)[0];
                lines.Add("alter domain " + full + " drop constraint if exists " + constraintName + ";");
            }

            foreach (var constraint in currentConstraints.Except(oldConstraints, StringComparer.Ordinal))
            {
                lines.Add("alter domain " + full + " add constraint " + constraint + ";");
            }
        }
        else
        {
            if (lines.Count == 0)
            {
                return "-- 当前种类不支持在 DataSurf 内修改；请使用 SQL 控制台重建。";
            }
        }

        var comment = _comment.Text?.Trim() ?? string.Empty;
        if (comment.Length > 0)
        {
            lines.Add("comment on " + (_originalKind == "domain" || index == 3 ? "domain " : "type ")
                      + full + " is " + Literal(comment) + ";");
        }
        else if (!_create && _originalComment.Length > 0)
        {
            lines.Add("comment on " + (_originalKind == "domain" ? "domain " : "type ") + full + " is null;");
        }

        return lines.Count == 0 ? "-- 没有需要执行的变更" : string.Join("\n", lines);
    }

    private string BuildCreateDomain(string full)
    {
        var ddl = "create domain " + full + " as " + (_domainBase.Text?.Trim() ?? string.Empty);
        var value = _domainDefault.Text?.Trim();
        if (!string.IsNullOrEmpty(value))
        {
            ddl += " default " + value;
        }

        if (_domainNotNull.IsChecked == true)
        {
            ddl += " not null";
        }

        foreach (var constraint in ParseLines(_domainConstraints.Text))
        {
            ddl += "\n    constraint " + constraint;
        }

        return ddl + ";";
    }

    private string[] AttributesInstance() =>
        ParseLines(_attributes.Text)
            .Select(line =>
            {
                var parts = line.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
                return parts.Length == 2 ? Quote(parts[0]) + " " + parts[1] : line;
            })
            .ToArray();

    private static string[] ParseLines(string? text) =>
        (text ?? string.Empty)
            .Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

    private static Dictionary<string, string> ParseAttributes(string? text)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var line in ParseLines(text))
        {
            var parts = line.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 2)
            {
                result[parts[0].Trim('"')] = parts[1].Trim();
            }
        }

        return result;
    }

    private static string Quote(string identifier) =>
        "\"" + identifier.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";

    private static string Literal(string value) =>
        "'" + value.Replace("'", "''", StringComparison.Ordinal) + "'";

    private async Task SubmitAsync()
    {
        if (_busy)
        {
            return;
        }

        _error.IsVisible = false;
        var sql = BuildSql();
        if (sql.StartsWith("--", StringComparison.Ordinal))
        {
            _error.Text = sql.TrimStart('-', ' ');
            _error.IsVisible = true;
            return;
        }

        _busy = true;
        _ok.IsEnabled = false;
        try
        {
            await _session.ExecuteAsync(sql, CancellationToken.None);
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

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && !_busy)
        {
            Close(false);
            e.Handled = true;
        }
    }
}
