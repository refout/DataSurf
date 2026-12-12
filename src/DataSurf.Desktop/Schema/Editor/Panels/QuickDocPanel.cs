using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Abstractions;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Schema.Editor.Panels;
/// <summary>
/// 光标停在对象名上时的浮层：身份、注释、列摘要、引用关系，末尾两个动作。
/// 只读，不编辑元数据；列超过 20 行时截断并提示看完整定义。
/// </summary>
internal sealed class QuickDocPanel : Border
{
    private const int MaxColumns = 20;

    private readonly TextBlock _title = new();
    private readonly TextBlock _subtitle = new();
    private readonly TextBlock _state = new();
    private readonly StackPanel _body = new() { Spacing = 2 };
    private readonly List<ColumnInfo> _columns = new();
    private readonly Button _more = new() { FontSize = 12, IsVisible = false };
    private readonly Button _definition = new() { FontSize = 12 };
    private readonly Button _copyQualified = new() { FontSize = 12 };
    private Button? _retry;
    private string _kind = "table";
    private bool _columnDoc;
    private int _moreExtra;

    public QuickDocPanel()
    {
        Width = 380;
        MaxHeight = 460;
        IsVisible = false;
        Background = Palette.SurfaceAlt;
        BorderBrush = Palette.Border;
        BorderThickness = new Thickness(1);
        CornerRadius = new CornerRadius(4);
        Padding = new Thickness(12, 10, 12, 10);
        HorizontalAlignment = HorizontalAlignment.Right;
        VerticalAlignment = VerticalAlignment.Top;
        Margin = new Thickness(0, 40, 12, 0);
        BoxShadow = new BoxShadows(new BoxShadow
        {
            OffsetX = 0,
            OffsetY = 4,
            Blur = 12,
            Color = Color.FromArgb(90, 0, 0, 0),
        });

        _title.FontSize = 13;
        _title.FontWeight = FontWeight.SemiBold;
        _title.Foreground = Palette.TextStrong;
        _title.TextTrimming = TextTrimming.CharacterEllipsis;

        _subtitle.FontSize = 11;
        _subtitle.Foreground = Palette.Faint;
        _subtitle.Margin = new Thickness(0, 1, 0, 0);

        _state.FontSize = 11;
        _state.Foreground = Palette.Error;
        _state.IsVisible = false;

        _definition.Content = Ui.T("QuickDoc Definition");
        _definition.Click += (_, _) => DefinitionRequested?.Invoke(Container, ObjectName);
        _copyQualified.Content = Ui.T("QuickDoc Copy Qualified");
        _copyQualified.Click += (_, _) => CopyRequested?.Invoke(QualifiedName);
        _more.Click += (_, _) =>
        {
            foreach (var column in _columns.Skip(MaxColumns))
            {
                AddColumnRow(column);
            }

            _more.IsVisible = false;
        };

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            Margin = new Thickness(0, 8, 0, 0),
            Children = { _definition, _copyQualified, _more },
        };

        var scroll = new ScrollViewer
        {
            Content = _body,
            MaxHeight = 320,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
        };

        Child = new StackPanel
        {
            Children = { _title, _subtitle, _state, scroll, actions },
        };
    }

    /// <summary>要打开完整定义的对象。</summary>
    public event Action<string, string>? DefinitionRequested;

    /// <summary>复制限定名，带引号。</summary>
    public event Action<string>? CopyRequested;

    /// <summary>点了引用关系里的目标表。</summary>
    public event Action<string, string, string>? ReferenceRequested;

    public string Container { get; private set; } = string.Empty;

    public string ObjectName { get; private set; } = string.Empty;

    /// <summary>列级浮层时为列名，否则为空。</summary>
    public string ColumnName { get; private set; } = string.Empty;

    public string QualifiedName => string.IsNullOrEmpty(Container)
        ? Quote(ObjectName) + (ColumnName is { Length: > 0 } column ? "." + Quote(column) : string.Empty)
        : Quote(Container) + "." + Quote(ObjectName)
          + (ColumnName is { Length: > 0 } column2 ? "." + Quote(column2) : string.Empty);

    /// <summary>隐藏快速文档面板。</summary>
    public void Hide() => IsVisible = false;

    /// <summary>拉一次结构并渲染；取不到元数据时留提示和重试按钮。</summary>
    public async Task ShowAsync(IDbSession session, string container, string name, string kind)
    {
        Container = container;
        ObjectName = name;
        ColumnName = string.Empty;
        _kind = kind;
        _columnDoc = false;
        _title.Text = name;
        _subtitle.Text = ComposeSubtitle();
        _body.Children.Clear();
        _state.IsVisible = false;
        _more.IsVisible = false;
        IsVisible = true;

        IReadOnlyList<ColumnInfo> columns;
        IReadOnlyList<ForeignKeyInfo> keys;
        try
        {
            columns = await session.GetColumnsAsync(container, name, CancellationToken.None);
            keys = await session.GetForeignKeysAsync(container, name, CancellationToken.None);
        }
        catch (ProviderException ex)
        {
            ShowError(ex.Message, session, container, name, kind);
            return;
        }

        AddSection(Ui.T("Comment"));
        var tableComment = await LoadTableCommentAsync(session, container, name);
        if (tableComment is { Length: > 0 })
        {
            AddText(tableComment, Palette.Text);
        }

        var comments = columns.Where(static column => !string.IsNullOrWhiteSpace(column.Comment)).Take(5).ToArray();
        if (comments.Length == 0 && tableComment is not { Length: > 0 })
        {
            AddText(session.Descriptor.Id.Equals("postgres", StringComparison.OrdinalIgnoreCase)
                ? Ui.T("No Table Comment")
                : Ui.T("Engine No Comment"), Palette.Faint);
        }

        foreach (var column in comments)
        {
            AddText(column.Name + "：" + column.Comment, Palette.Text);
        }

        AddSection(Ui.T("Columns Count", columns.Count));
        _columns.Clear();
        _columns.AddRange(columns);
        if (columns.Count == 0)
        {
            AddText(Ui.T("No Columns Read"), Palette.Faint);
        }

        foreach (var column in columns.Take(MaxColumns))
        {
            AddColumnRow(column);
        }

        if (columns.Count > MaxColumns)
        {
            _moreExtra = columns.Count - MaxColumns;
            _more.Content = Ui.T("QuickDoc Show More", _moreExtra);
            _more.IsVisible = true;
        }
        else
        {
            _more.IsVisible = false;
        }

        AddSection(Ui.T("References"));
        if (keys.Count == 0)
        {
            AddText(Ui.T("No Foreign Keys"), Palette.Faint);
        }

        foreach (var key in keys)
        {
            AddReferenceRow(key);
        }
    }

    /// <summary>列级文档：类型、可空、默认值、注释与外键指向。</summary>
    public async Task ShowColumnAsync(IDbSession session, string container, string table, string column)
    {
        Container = container;
        ObjectName = table;
        ColumnName = column;
        _kind = "table";
        _columnDoc = true;
        _title.Text = column;
        _subtitle.Text = ComposeSubtitle();
        _body.Children.Clear();
        _columns.Clear();
        _more.IsVisible = false;
        _state.IsVisible = false;
        IsVisible = true;

        IReadOnlyList<ColumnInfo> columns;
        IReadOnlyList<ForeignKeyInfo> keys;
        try
        {
            columns = await session.GetColumnsAsync(container, table, CancellationToken.None);
            keys = await session.GetForeignKeysAsync(container, table, CancellationToken.None);
        }
        catch (ProviderException ex)
        {
            ShowError(ex.Message, session, container, table, "table");
            return;
        }

        var info = columns.FirstOrDefault(item => item.Name.Equals(column, StringComparison.OrdinalIgnoreCase));
        if (info is null)
        {
            AddText(Ui.T("Column Not Found", table, column), Palette.Error);
            return;
        }

        AddSection(Ui.T("Type"));
        AddText(info.TypeName, Palette.Text);
        AddSection(Ui.T("Constraints"));
        AddText(info.Nullable ? Ui.T("Nullable") : Ui.T("NotNull"), Palette.Text);
        if (info.IsPrimaryKey)
        {
            AddText(Ui.T("Primary Key"), Palette.Text);
        }

        if (info.DefaultValue is { Length: > 0 } defaultValue)
        {
            AddText(Ui.T("Default Value", defaultValue), Palette.Text);
        }

        AddSection(Ui.T("Comment"));
        if (!string.IsNullOrWhiteSpace(info.Comment))
        {
            AddText(info.Comment, Palette.Text);
        }
        else
        {
            AddText(session.Descriptor.Id.Equals("postgres", StringComparison.OrdinalIgnoreCase)
                ? Ui.T("No Column Comment")
                : Ui.T("Engine No Comment"), Palette.Faint);
        }

        AddSection(Ui.T("References"));
        var outgoing = keys.Where(key => key.Column.Equals(column, StringComparison.OrdinalIgnoreCase)).ToArray();
        if (outgoing.Length == 0)
        {
            AddText(Ui.T("No Column Foreign Key"), Palette.Faint);
        }

        foreach (var key in outgoing)
        {
            AddReferenceRow(key);
        }
    }

    /// <summary>表注释只有 PostgreSQL 这类带 pg_description 的库才有；取不到就不显示，不当成错误。</summary>
    private static async Task<string?> LoadTableCommentAsync(IDbSession session, string container, string name)
    {
        if (!session.Descriptor.Id.Equals("postgres", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var schema = (string.IsNullOrEmpty(container) ? "public" : container).Replace("'", "''", StringComparison.Ordinal);
        var table = name.Replace("'", "''", StringComparison.Ordinal);
        try
        {
            var result = await session.ExecuteAsync(
                "select obj_description('" + schema + "." + table + "'::regclass, 'pg_class')",
                CancellationToken.None);
            return result.Rows.Count > 0 ? result.Rows[0][0] as string : null;
        }
        catch (ProviderException)
        {
            return null;
        }
    }

    /// <summary>列行：名字、类型、主键/非空标记、默认值。</summary>
    private void AddColumnRow(ColumnInfo column)
    {
        var flags = new List<string>();
        if (column.IsPrimaryKey)
        {
            flags.Add("PK");
        }

        if (!column.Nullable)
        {
            flags.Add("NOT NULL");
        }

        var row = new DockPanel { LastChildFill = true, Margin = new Thickness(0, 1, 0, 1) };
        var name = new TextBlock
        {
            Text = column.Name,
            FontSize = 12,
            Foreground = Palette.TextStrong,
            Width = 130,
            TextTrimming = TextTrimming.CharacterEllipsis,
        };
        var type = new TextBlock
        {
            Text = column.TypeName + (flags.Count > 0 ? " · " + string.Join(" · ", flags) : string.Empty)
                   + (column.DefaultValue is { Length: > 0 } defaultValue ? Ui.T("Default Value Inline", defaultValue) : string.Empty),
            FontSize = 11,
            Foreground = Palette.Muted,
            TextTrimming = TextTrimming.CharacterEllipsis,
        };
        ToolTip.SetTip(type, column.Comment is { Length: > 0 } comment
            ? type.Text + "\n" + comment
            : type.Text);
        DockPanel.SetDock(name, Dock.Left);
        row.Children.Add(name);
        row.Children.Add(type);
        _body.Children.Add(row);
    }

    /// <summary>引用行：本表列 → 目标表.列，点击跳到目标表。</summary>
    private void AddReferenceRow(ForeignKeyInfo key)
    {
        var button = new Button
        {
            Content = key.Column + " → " + key.RefTable + "." + key.RefColumn,
            FontSize = 11,
            HorizontalAlignment = HorizontalAlignment.Left,
            Padding = new Thickness(0),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
        };
        button.Click += (_, _) => ReferenceRequested?.Invoke(key.RefContainer, key.RefTable, key.RefColumn);
        _body.Children.Add(button);
    }

    private void ShowError(string message, IDbSession session, string container, string name, string kind)
    {
        _body.Children.Clear();
        _state.Text = message;
        _state.IsVisible = true;
        _retry = new Button { Content = Ui.T("Retry"), FontSize = 12 };
        _retry.Click += async (_, _) => await ShowAsync(session, container, name, kind);
        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Margin = new Thickness(0, 6, 0, 0),
            Children = { _retry },
        };
        _body.Children.Add(row);
    }

    private void AddSection(string text)
    {
        _body.Children.Add(new TextBlock
        {
            Text = text,
            FontSize = 11,
            Foreground = Palette.Faint,
            Margin = new Thickness(0, 8, 0, 2),
        });
    }

    private void AddText(string text, IBrush brush)
    {
        _body.Children.Add(new TextBlock
        {
            Text = text,
            FontSize = 11,
            Foreground = brush,
            TextWrapping = TextWrapping.Wrap,
        });
    }

    /// <summary>按当前对象身份重拼副标题；列级走“列 · 表 · 容器”，对象级走“类型 · 容器”。</summary>
    private string ComposeSubtitle()
    {
        var container = string.IsNullOrEmpty(Container) ? Ui.T("Object Default Container") : Container;
        if (_columnDoc)
        {
            return Ui.T("Column Label") + " · " + ObjectName + " · " + container;
        }

        var kindLabel = _kind.Equals("view", StringComparison.OrdinalIgnoreCase)
            ? Ui.T("Object Kind View")
            : Ui.T("Object Kind Table");
        return kindLabel + " · " + container;
    }

    /// <summary>切语言后无条件重设副标题与动作按钮文案。</summary>
    internal void RefreshLanguage()
    {
        _subtitle.Text = ComposeSubtitle();
        _definition.Content = Ui.T("QuickDoc Definition");
        _copyQualified.Content = Ui.T("QuickDoc Copy Qualified");
        if (_more.IsVisible)
        {
            _more.Content = Ui.T("QuickDoc Show More", _moreExtra);
        }

        if (_retry is not null)
        {
            _retry.Content = Ui.T("Retry");
        }
    }

    /// <summary>自检回读：副标题当前文案。</summary>
    internal string SubtitleForTest => _subtitle.Text ?? string.Empty;

    /// <summary>自检回读：完整定义按钮文案。</summary>
    internal string DefinitionButtonForTest => _definition.Content?.ToString() ?? string.Empty;

    /// <summary>自检回读：复制限定名按钮文案。</summary>
    internal string CopyQualifiedButtonForTest => _copyQualified.Content?.ToString() ?? string.Empty;

    /// <summary>自检回读：当前 body 内分区标题与内文文本。</summary>
    internal IReadOnlyList<string> BodyTextsForTest =>
        _body.Children.OfType<TextBlock>().Select(block => block.Text ?? string.Empty).ToArray();

    /// <summary>自检播种：不经过会话拉取，直接把对象身份填进浮层。</summary>
    internal void SeedDetailForTest(string container, string name, string kind, string? columnName)
    {
        Container = container;
        ObjectName = name;
        ColumnName = columnName ?? string.Empty;
        _columnDoc = !string.IsNullOrEmpty(ColumnName);
        _kind = kind;
        _title.Text = ColumnName.Length > 0 ? ColumnName : name;
        _subtitle.Text = ComposeSubtitle();
        IsVisible = true;
    }

    private static string Quote(string identifier) =>
        "\"" + identifier.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
}
