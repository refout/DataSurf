using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using DataSurf.Abstractions;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Schema.Editor.Panels;
/// <summary>
/// 右侧对象详情。选中左树里的表或视图时出现，两个页签：
/// 列（名称 / 类型 / 主键 / 可空）与 DDL（视图取服务器原文，表由 provider 汇总）。
/// 宽度固定 300 px，是"看"而不是"改"的地方。
/// </summary>
internal sealed partial class ObjectPanel : Border
{
    private readonly TextBlock _title = new();
    private readonly TextBlock _subtitle = new();
    private readonly StackPanel _columns = new() { Spacing = 0 };
    private readonly TextBox _ddl = new();
    private readonly ScrollViewer _columnScroll;
    private readonly ScrollViewer _ddlScroll;
    private readonly TextBlock _columnTab = new() { Text = Ui.T("Columns"), FontSize = 12 };
    private readonly TextBlock _ddlTab = new() { Text = "DDL", FontSize = 12 };
    private readonly TextBlock _privilegeTab = new() { Text = Ui.T("Privileges"), FontSize = 12 };
    private readonly TextBlock _dependencyTab = new() { Text = Ui.T("Dependencies"), FontSize = 12 };
    private readonly Border _columnTabHost;
    private readonly Border _ddlTabHost;
    private readonly Border _privilegeTabHost;
    private readonly Border _dependencyTabHost;
    private readonly TextBlock _privilegeText = new();
    private readonly TextBlock _dependencyText = new();
    private readonly ScrollViewer _privilegeScroll = new();
    private readonly ScrollViewer _dependencyScroll = new();
    private IDbSession? _session;
    private string _container = string.Empty;
    private string _name = string.Empty;
    private string _kind = "table";
    private int _columnCount;

    public ObjectPanel()
    {
        Width = 300;
        IsVisible = false;
        Background = Palette.Surface;
        BorderBrush = Palette.Border;
        BorderThickness = new Thickness(1, 0, 0, 0);

        _title.FontSize = 13;
        _title.FontWeight = FontWeight.SemiBold;
        _title.Foreground = Palette.TextStrong;
        _title.TextTrimming = TextTrimming.CharacterEllipsis;

        _subtitle.FontSize = 11;
        _subtitle.Foreground = Palette.Faint;
        _subtitle.Margin = new Thickness(0, 1, 0, 0);

        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { _title, _subtitle } };

        var close = new Button
        {
            Classes = { "icon" },
            Content = Icons.View("close", Tokens.IconSize, Palette.Muted),
            VerticalAlignment = VerticalAlignment.Center,
        };
        close.Click += (_, _) => Hide();

        var header = new DockPanel
        {
            Margin = new Thickness(12, 0, 6, 0),
            LastChildFill = false,
        };
        header.Children.Add(text);
        DockPanel.SetDock(close, Dock.Right);
        header.Children.Add(close);

        _columnTabHost = Tab(_columnTab, () => ShowTab(DetailTab.Columns));
        _ddlTabHost = Tab(_ddlTab, () => ShowTab(DetailTab.Ddl));
        _privilegeTabHost = Tab(_privilegeTab, () => ShowTab(DetailTab.Privileges));
        _dependencyTabHost = Tab(_dependencyTab, () => ShowTab(DetailTab.Dependencies));

        var tabs = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Background = Palette.SurfaceAlt,
            Children = { _columnTabHost, _ddlTabHost, _privilegeTabHost, _dependencyTabHost },
        };

        _columns.Margin = new Thickness(0, 4, 0, 8);
        _columnScroll = new ScrollViewer { Content = _columns, Padding = new Thickness(0) };

        _ddl.FontFamily = FontFamily.Parse(Palette.MonoFont);
        _ddl.FontSize = 12;
        _ddl.Foreground = Palette.Code;
        _ddl.Background = Palette.Background;
        _ddl.BorderThickness = new Thickness(0);
        _ddl.IsReadOnly = true;
        _ddl.AcceptsReturn = true;
        _ddl.TextWrapping = TextWrapping.NoWrap;
        _ddl.Margin = new Thickness(8, 6);
        _ddlScroll = new ScrollViewer
        {
            Content = _ddl,
            IsVisible = false,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
        };

        _copyDdl = DdlAction(Ui.T("Copy"), () => _ = CopyDdlAsync());
        _saveDdl = DdlAction(Ui.T("Save As…"), () => _ = SaveDdlAsync());
        _openDdl = DdlAction(Ui.T("New Tab"), () =>
        {
            if (!string.IsNullOrWhiteSpace(_ddl.Text))
            {
                OpenDdlRequested?.Invoke(_ddl.Text);
            }
        });
        _regenerate = DdlAction(Ui.T("Regenerate"), () => _ = RegenerateDdlAsync());

        var ddlActions = new StackPanel
        {
            Orientation = Avalonia.Layout.Orientation.Horizontal,
            Spacing = 6,
            Margin = new Thickness(8, 6, 8, 0),
            Children = { _copyDdl, _saveDdl, _openDdl, _regenerate },
        };

        _optionsRow = BuildOptionsRow();

        var ddlBody = new DockPanel();
        DockPanel.SetDock(ddlActions, Dock.Top);
        ddlBody.Children.Add(ddlActions);
        DockPanel.SetDock(_optionsRow, Dock.Top);
        ddlBody.Children.Add(_optionsRow);
        ddlBody.Children.Add(_ddlScroll);

        foreach (var block in new[] { _privilegeText, _dependencyText })
        {
            block.FontFamily = FontFamily.Parse(Palette.MonoFont);
            block.FontSize = 11;
            block.Foreground = Palette.Text;
            block.TextWrapping = TextWrapping.Wrap;
            block.Margin = new Thickness(10, 8);
        }

        _privilegeScroll.Content = _privilegeText;
        _privilegeScroll.IsVisible = false;
        _dependencyScroll.Content = _dependencyText;
        _dependencyScroll.IsVisible = false;
        var body = new Panel { Children = { _columnScroll, ddlBody, _privilegeScroll, _dependencyScroll } };
        _ddlHost = ddlBody;

        var root = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(header, Dock.Top);
        root.Children.Add(header);
        DockPanel.SetDock(tabs, Dock.Top);
        root.Children.Add(tabs);
        root.Children.Add(body);

        Child = root;
        ShowTab(DetailTab.Columns);
    }

    /// <summary>面板自己关掉时通知外壳，让菜单里的勾选状态跟着复位。</summary>
    public event Action? Closed;

    /// <summary>把定义送进新标签页。</summary>
    public event Action<string>? OpenDdlRequested;

    private Control? _ddlHost;

    private bool _loadingDdl;

    private readonly DdlEditorOptions _ddlOptions = DdlEditorOptions.Default();

    private StackPanel? _optionsRow;

    private Button? _copyDdl;
    private Button? _saveDdl;
    private Button? _openDdl;
    private Button? _regenerate;
    private TextBlock? _schemaToggle;
    private TextBlock? _quoteToggle;
    private TextBlock? _commentToggle;
    private TextBlock? _indexToggle;
    private Button? _resetOptions;
    private Button? _hideOptions;
    private Button? _toggleOptions;

    /// <summary>顶部小动作按钮：文字小、无边框，跟工具条口径一致。</summary>
    private static Button DdlAction(string text, Action click)
    {
        var button = new Button
        {
            Content = new TextBlock { Text = text, FontSize = 12, Foreground = Palette.Accent },
            Padding = new Thickness(6, 2),
            MinHeight = 0,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
        };
        button.Click += (_, _) => click();
        return button;
    }

    private StackPanel BuildOptionsRow()
    {
        var row = new StackPanel
        {
            Orientation = Avalonia.Layout.Orientation.Horizontal,
            Spacing = 8,
            Margin = new Thickness(8, 0, 8, 6),
        };

        _schemaToggle = OptionToggle(Ui.T("Include Schema"), () => _ddlOptions.IncludeSchema, value => _ddlOptions.IncludeSchema = value);
        _quoteToggle = OptionToggle(Ui.T("Quote Identifiers"), () => _ddlOptions.QuoteIdentifiers, value => _ddlOptions.QuoteIdentifiers = value);
        _commentToggle = OptionToggle(Ui.T("Include Comments"), () => _ddlOptions.IncludeComments, value => _ddlOptions.IncludeComments = value);
        _indexToggle = OptionToggle(Ui.T("Include Indexes"), () => _ddlOptions.IncludeIndexes, value => _ddlOptions.IncludeIndexes = value);
        row.Children.Add(_schemaToggle);
        row.Children.Add(_quoteToggle);
        row.Children.Add(_commentToggle);
        row.Children.Add(_indexToggle);

        row.Children.Add(new Panel { Width = 8 });

        _resetOptions = DdlAction(Ui.T("Reset Options"), () =>
        {
            _ddlOptions.ResetToDefaults();
            ApplyOptionsVisibility();
        });
        _hideOptions = DdlAction(Ui.T("Hide Options"), () =>
        {
            _ddlOptions.HideOptions();
            ApplyOptionsVisibility();
        });
        _toggleOptions = DdlAction(Ui.T("Toggle Options"), () =>
        {
            _ddlOptions.ToggleOptionsVisibility();
            ApplyOptionsVisibility();
        });
        row.Children.Add(_resetOptions);
        row.Children.Add(_hideOptions);
        row.Children.Add(_toggleOptions);
        return row;
    }

    private TextBlock OptionToggle(string text, Func<bool> get, Action<bool> set)
    {
        var label = new TextBlock
        {
            FontSize = 11,
            Foreground = Palette.Muted,
            VerticalAlignment = VerticalAlignment.Center,
            Tag = text,
        };

        void Paint() => label.Text = (get() ? "● " : "○ ") + text;
        label.PointerPressed += (_, _) =>
        {
            set(!get());
            Paint();
        };
        Paint();
        return label;
    }

    private static void RepaintToggle(TextBlock label, Func<bool> get)
    {
        var text = (string)label.Tag!;
        label.Text = (get() ? "● " : "○ ") + text;
    }

    private void ApplyOptionsVisibility()
    {
        if (_optionsRow is not null)
        {
            _optionsRow.IsVisible = _ddlOptions.OptionsVisible;
        }
    }

    private async Task CopyDdlAsync()
    {
        if (string.IsNullOrWhiteSpace(_ddl.Text))
        {
            return;
        }

        await ClipboardText.SetAsync(this, _ddl.Text);
        SetStatus(Ui.T("Definition Copied"));
    }

    private async Task SaveDdlAsync()
    {
        if (TopLevel.GetTopLevel(this)?.StorageProvider is not { } storage)
        {
            return;
        }

        var file = await storage.SaveFilePickerAsync(new Avalonia.Platform.Storage.FilePickerSaveOptions
        {
            Title = Ui.T("Save Definition"),
            SuggestedFileName = _name + ".sql",
            DefaultExtension = "sql",
            FileTypeChoices = new[]
            {
                new Avalonia.Platform.Storage.FilePickerFileType("SQL") { Patterns = new[] { "*.sql" } },
            },
        });

        if (file is null)
        {
            return;
        }

        var path = file.TryGetLocalPath() ?? Path.Combine(Path.GetTempPath(), file.Name);
        await SaveDdlToPathAsync(path);
        SetStatus(Ui.T("Definition Saved", path));
    }

    private Task SaveDdlToPathAsync(string path) => File.WriteAllTextAsync(path, _ddl.Text);

    /// <summary>关闭对象面板并触发 <see cref="Closed"/>。</summary>
    public void Hide()
    {
        IsVisible = false;
        Closed?.Invoke();
    }

    /// <summary>在面板中打开指定对象，载入列、DDL 等详情。</summary>
    /// <param name="session">当前会话。</param>
    /// <param name="container">对象所在容器（schema 等）。</param>
    /// <param name="name">对象名。</param>
    /// <param name="kind">对象类型。</param>
    public async Task ShowAsync(IDbSession session, string container, string name, string kind)
    {
        _session = session;
        _container = container;
        _name = name;
        _kind = kind;

        _title.Text = name;
        _subtitle.Text = ComposeSubtitle();
        _columns.Children.Clear();
        _ddl.Text = string.Empty;
        IsVisible = true;
        ShowTab(DetailTab.Columns);

        SetStatus(Ui.T("Loading Columns…"));
        try
        {
            var columns = await session.GetColumnsAsync(container, name, CancellationToken.None);
            if (_name != name)
            {
                return;
            }

            _columnCount = columns.Count;
            _subtitle.Text = ComposeSubtitle();

            foreach (var column in columns)
            {
                _columns.Children.Add(ColumnRow(column));
            }

            if (columns.Count == 0)
            {
                _columns.Children.Add(new TextBlock
                {
                    Text = Ui.T("No Readable Columns"),
                    FontSize = 12,
                    Foreground = Palette.Faint,
                    Margin = new Thickness(12, 6),
                });
            }
        }
        catch (ProviderException ex)
        {
            _columns.Children.Add(new TextBlock
            {
                Text = ex.Message,
                FontSize = 12,
                Foreground = Palette.Error,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(12, 6),
            });
        }
    }







    /// <summary>清掉已缓存的定义并重新从服务器拉取；“重新生成”按钮与无人值守自检共用。</summary>
    internal Task RegenerateDdlAsync()
    {
        _ddl.Text = string.Empty;
        return ShowDdlAsync();
    }

    internal void ShowDetailTabForDebug(string tab)
    {
        ShowTab(tab.ToLowerInvariant() switch
        {
            "ddl" => DetailTab.Ddl,
            "privilege" or "privileges" => DetailTab.Privileges,
            "dependency" or "dependencies" => DetailTab.Dependencies,
            _ => DetailTab.Columns,
        });
    }

    /// <summary>拉取并展示对象的服务器定义 DDL。</summary>
    public async Task ShowDdlAsync()
    {
        if (_session is null || _loadingDdl)
        {
            return;
        }

        _loadingDdl = true;
        ShowTab(DetailTab.Ddl);
        _loadingDdl = false;
        if (!string.IsNullOrWhiteSpace(_ddl.Text))
        {
            return;
        }

        _ddl.Text = "-- " + Ui.T("Reading…");
        try
        {
            var definition = await _session.GetObjectDefinitionAsync(_container, _name, CancellationToken.None);
            if (string.IsNullOrWhiteSpace(definition))
            {
                _ddl.Text = "-- " + Ui.T("No Readable Definition", _kind + " " + _name);
            }
            else
            {
                _ddl.Text = IsServerOriginal(definition) || definition.Contains("非服务器原始", StringComparison.Ordinal)
                ? definition
                : "-- " + Ui.T("Definition Rebuilt") + "\n\n" + definition;
            }
        }
        catch (ProviderException ex)
        {
            var denied = ex.Message.Contains("permission", StringComparison.OrdinalIgnoreCase)
                || ex.Message.Contains("权限", StringComparison.Ordinal);
            _ddl.Text = denied
                ? "-- " + ex.Message + "\n-- " + Ui.T("Privilege Required")
                : "-- " + ex.Message;
        }
    }

    /// <summary>服务端回的是原文还是按结构拼的，用定义里的 DDL 关键字判断。</summary>
    private static bool IsServerOriginal(string ddl)
    {
        foreach (var marker in new[]
                 {
                     "create view", "create or replace view", "create materialized view",
                     "create function", "create or replace function", "create procedure",
                     "create trigger", "create or replace trigger", "create type",
                 })
        {
            if (ddl.Contains(marker, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private void SetStatus(string message) => _subtitle.Text = message;

    /// <summary>按当前对象身份重拼副标题：容器 · 类型 · N 列；容器为空时省略容器段。</summary>
    private string ComposeSubtitle()
    {
        var kindLabel = _kind.Equals("view", StringComparison.OrdinalIgnoreCase)
            ? Ui.T("Object Kind View")
            : Ui.T("Object Kind Table");
        var parts = new List<string>();
        if (!string.IsNullOrEmpty(_container))
        {
            parts.Add(_container);
        }

        parts.Add(kindLabel);
        if (_columnCount > 0)
        {
            parts.Add(Ui.T("Object Columns Count", _columnCount));
        }

        return string.Join(" · ", parts);
    }

    /// <summary>切语言后无条件重设副标题、页签、DDL 按钮与选项标签；状态消息下次刷新自行覆盖。</summary>
    internal void RefreshLanguage()
    {
        _subtitle.Text = ComposeSubtitle();
        _columnTab.Text = Ui.T("Columns");
        _privilegeTab.Text = Ui.T("Privileges");
        _dependencyTab.Text = Ui.T("Dependencies");
        SetButtonText(_copyDdl, Ui.T("Copy"));
        SetButtonText(_saveDdl, Ui.T("Save As…"));
        SetButtonText(_openDdl, Ui.T("New Tab"));
        SetButtonText(_regenerate, Ui.T("Regenerate"));
        if (_schemaToggle is not null)
            RepaintToggle(_schemaToggle, () => _ddlOptions.IncludeSchema);
        if (_quoteToggle is not null)
            RepaintToggle(_quoteToggle, () => _ddlOptions.QuoteIdentifiers);
        if (_commentToggle is not null)
            RepaintToggle(_commentToggle, () => _ddlOptions.IncludeComments);
        if (_indexToggle is not null)
            RepaintToggle(_indexToggle, () => _ddlOptions.IncludeIndexes);
        SetButtonText(_resetOptions, Ui.T("Reset Options"));
        SetButtonText(_hideOptions, Ui.T("Hide Options"));
        SetButtonText(_toggleOptions, Ui.T("Toggle Options"));
    }

    private static void SetButtonText(Button? button, string text)
    {
        if (button?.Content is TextBlock block)
        {
            block.Text = text;
        }
    }

    /// <summary>自检回读：副标题当前文案。</summary>
    internal string SubtitleForTest => _subtitle.Text ?? string.Empty;

    /// <summary>自检回读：列页签标题。</summary>
    internal string ColumnTabForTest => _columnTab.Text ?? string.Empty;

    /// <summary>自检回读：权限页签标题。</summary>
    internal string PrivilegeTabForTest => _privilegeTab.Text ?? string.Empty;

    /// <summary>自检回读：DDL“新标签页”按钮文案。</summary>
    internal string NewTabButtonForTest =>
        _openDdl?.Content is TextBlock block ? block.Text ?? string.Empty : string.Empty;

    /// <summary>自检播种：不经过会话拉取，直接把对象身份与列数填进面板。</summary>
    internal void SeedDetailForTest(string container, string name, string kind, int columns)
    {
        _container = container;
        _name = name;
        _kind = kind;
        _columnCount = columns;
        _title.Text = name;
        _subtitle.Text = ComposeSubtitle();
        IsVisible = true;
    }

    private enum DetailTab
    {
        Columns,
        Ddl,
        Privileges,
        Dependencies,
    }

    private void ShowTab(DetailTab tab)
    {
        _columnScroll.IsVisible = tab == DetailTab.Columns;
        _ddlScroll.IsVisible = tab == DetailTab.Ddl;
        if (_ddlHost is not null)
        {
            _ddlHost.IsVisible = tab == DetailTab.Ddl;
        }

        _privilegeScroll.IsVisible = tab == DetailTab.Privileges;
        _dependencyScroll.IsVisible = tab == DetailTab.Dependencies;
        Paint(_columnTab, _columnTabHost, tab == DetailTab.Columns);
        Paint(_ddlTab, _ddlTabHost, tab == DetailTab.Ddl);
        Paint(_privilegeTab, _privilegeTabHost, tab == DetailTab.Privileges);
        Paint(_dependencyTab, _dependencyTabHost, tab == DetailTab.Dependencies);

        if (tab == DetailTab.Ddl)
        {
            _ = ShowDdlAsync();
        }
        else if (tab == DetailTab.Privileges)
        {
            _ = LoadPrivilegesAsync();
        }
        else if (tab == DetailTab.Dependencies)
        {
            _ = LoadDependenciesAsync();
        }

        static void Paint(TextBlock label, Border host, bool selected)
        {
            label.Foreground = selected ? Palette.TextStrong : Palette.Muted;
            host.Background = selected ? Palette.Surface : Brushes.Transparent;
            host.BorderThickness = new Thickness(0, 0, 0, selected ? 2 : 0);
            host.BorderBrush = Palette.Accent;
        }
    }

    private async Task LoadPrivilegesAsync()
    {
        if (_session is null)
        {
            return;
        }

        _privilegeText.Text = Ui.T("Reading…");
        if (_kind is not ("table" or "view"))
        {
            _privilegeText.Text = Ui.T("No Table Privilege View");
            return;
        }

        try
        {
            var owner = await _session.ExecuteWithParametersAsync(
                """
                select pg_get_userbyid(c.relowner)
                from pg_class c
                join pg_namespace n on n.oid = c.relnamespace
                where n.nspname = @p1 and c.relname = @p2
                """,
                new object?[] { _container, _name },
                DataSurf.Abstractions.SqlParameterStyle.Named,
                CancellationToken.None);
            var grants = await _session.ExecuteWithParametersAsync(
                """
                select grantee, privilege_type, is_grantable
                from information_schema.role_table_grants
                where table_schema = @p1 and table_name = @p2
                order by grantee, privilege_type
                """,
                new object?[] { _container, _name },
                DataSurf.Abstractions.SqlParameterStyle.Named,
                CancellationToken.None);

            var lines = new List<string>();
            if (owner.Rows.Count > 0)
            {
                lines.Add(Ui.T("Owner", Convert.ToString(owner.Rows[0][0]) ?? string.Empty));
            }

            if (grants.Rows.Count == 0)
            {
                lines.Add(Ui.T("No Explicit Grants"));
            }
            else
            {
                foreach (var row in grants.Rows)
                {
                    var grantable = Convert.ToString(row[2])?.Equals("YES", StringComparison.OrdinalIgnoreCase) == true
                        ? Ui.T("Grantable")
                        : string.Empty;
                    lines.Add(Convert.ToString(row[0]) + "  " + Convert.ToString(row[1]) + grantable);
                }
            }

            _privilegeText.Text = string.Join("\n", lines);
        }
        catch (Exception ex)
        {
            _privilegeText.Text = ex.Message;
        }
    }

    private async Task LoadDependenciesAsync()
    {
        if (_session is null)
        {
            return;
        }

        if (_kind is not ("table" or "view"))
        {
            _dependencyText.Text = Ui.T("No Dependency View");
            return;
        }

        _dependencyText.Text = Ui.T("Reading…");
        if (!DataSurf.Core.Schema.Dependency.ReferencingRows.SupportsCatalog(_session.Dialect))
        {
            _dependencyText.Text = Ui.T("Dependency Catalog Unsupported", _session.Dialect.Id ?? string.Empty);
            return;
        }

        try
        {
            var family = await SchemaRestFamily.LoadAsync(_session, _container, _name, CancellationToken.None);
            _dependencyText.Text = family.Count == 0
                ? Ui.T("No Dependents")
                : string.Join("\n", family.Select(item => item.Kind + "  " + item.Name));
        }
        catch (Exception ex)
        {
            _dependencyText.Text = ex.Message;
        }
    }

    private Border Tab(TextBlock label, Action onClick)
    {
        var host = new Border
        {
            Padding = new Thickness(12, 6),
            Child = label,
            Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand),
        };
        host.PointerPressed += (_, _) => onClick();
        return host;
    }

    /// <summary>
    /// 一行一列：名字在左（主键带一枚 PK 角标），类型贴右。
    /// 类型用等宽字，长度不一时右边仍是一条直线。
    /// </summary>
    private static Control ColumnRow(ColumnInfo column)
    {
        var name = new TextBlock
        {
            Text = column.Name,
            FontSize = 12,
            Foreground = Palette.Text,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxWidth = 120,
        };

        var left = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 5,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { name },
        };

        if (column.IsPrimaryKey)
        {
            left.Children.Add(new Border
            {
                Background = Palette.AccentSoft,
                CornerRadius = new CornerRadius(2),
                Padding = new Thickness(3, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = "PK",
                    FontSize = 9,
                    Foreground = Palette.Accent,
                },
            });
        }

        if (!column.Nullable)
        {
            left.Children.Add(new TextBlock
            {
                Text = "NOT NULL",
                FontSize = 9,
                Foreground = Palette.Faint,
                VerticalAlignment = VerticalAlignment.Center,
            });
        }

        var type = new TextBlock
        {
            Text = column.TypeName.ToLowerInvariant(),
            FontFamily = FontFamily.Parse(Palette.MonoFont),
            FontSize = 11,
            Foreground = Palette.Muted,
            MaxWidth = 180,
            TextTrimming = TextTrimming.CharacterEllipsis,
            TextAlignment = TextAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(6, 0, 0, 0),
        };

        var row = new DockPanel
        {
            Margin = new Thickness(12, 0, 10, 0),
            LastChildFill = true,
            Children = { left },
        };
        DockPanel.SetDock(type, Dock.Right);
        row.Children.Insert(0, type);
        return row;
    }
}
