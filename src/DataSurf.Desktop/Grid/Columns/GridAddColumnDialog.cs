using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Core.Sql;

namespace DataSurf.Desktop.Grid.Columns;

/// <summary>“结果网格加列”计划：DDL 文本与列定义一并交回外壳执行。</summary>
public sealed record AddColumnPlan(string ColumnName, string TypeName, bool NotNull, string DefaultExpression, string Ddl);

/// <summary>
/// 结果网格“加列”确认框：填列名/类型/可空/默认值，预览 <c>ALTER TABLE ... ADD COLUMN</c>；
/// 可取消，不直接落库。标识符按会话方言引用（PG 双引号、MySQL 反引号、SQL Server 方括号）。
/// </summary>
internal sealed class GridAddColumnDialog : Window
{
    private static readonly string[] SuggestedTypes =
    [
        "int", "bigint", "varchar(255)", "text", "numeric(18,2)", "boolean", "date", "timestamp", "real",
    ];

    private readonly string? _schema;
    private readonly string _table;
    private readonly SqlDialect _dialect;
    private readonly TextBox _name;
    private readonly ComboBox _type;
    private readonly ToggleButton _notNull;
    private readonly TextBox _default;
    private readonly TextBlock _preview;

    private GridAddColumnDialog(string? schema, string table, SqlDialect dialect)
    {
        _schema = schema;
        _table = table;
        _dialect = dialect;

        Title = "加列 · " + table;
        Width = 480;
        Height = 360;
        Background = Palette.Background;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        _name = new TextBox { PlaceholderText = "新列名", FontFamily = new FontFamily("Cascadia Mono, Consolas, monospace") };
        _type = new ComboBox { ItemsSource = SuggestedTypes, IsEditable = true, SelectedIndex = 1 };
        _notNull = new ToggleButton { Content = "NOT NULL", IsChecked = false };
        _default = new TextBox { PlaceholderText = "默认值表达式（可空），如 CURRENT_TIMESTAMP" };
        _preview = new TextBlock
        {
            FontFamily = new FontFamily("Cascadia Mono, Consolas, monospace"),
            FontSize = 12,
            Foreground = Palette.Muted,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 10, 0, 0),
        };

        _name.TextChanged += (_, _) => RefreshPreview();
        _type.SelectionChanged += (_, _) => RefreshPreview();
        _type.LostFocus += (_, _) => RefreshPreview();
        _notNull.IsCheckedChanged += (_, _) => RefreshPreview();
        _default.TextChanged += (_, _) => RefreshPreview();

        var rows = new StackPanel { Spacing = 10, Margin = new Thickness(16, 16, 16, 8) };
        rows.Children.Add(Row("列名", _name));
        rows.Children.Add(Row("类型", _type));
        rows.Children.Add(_notNull);
        rows.Children.Add(Row("默认值", _default));
        rows.Children.Add(_preview);

        var confirm = new Button { Content = "生成并执行", MinWidth = 104, IsDefault = true };
        confirm.Click += (_, _) => Confirm();
        var cancel = new Button { Content = "取消", MinWidth = 80, IsCancel = true };
        cancel.Click += (_, _) => Close(null);
        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(16, 0, 16, 16),
            Children = { cancel, confirm },
        };

        var root = new DockPanel();
        DockPanel.SetDock(actions, Dock.Bottom);
        root.Children.Add(actions);
        root.Children.Add(rows);
        Content = root;

        RefreshPreview();
    }

    public static Task<AddColumnPlan?> ShowAsync(Window owner, string? schema, string table, SqlDialect dialect) =>
        new GridAddColumnDialog(schema, table, dialect).ShowDialog<AddColumnPlan?>(owner);

    internal string? PreviewForTest => _preview.Text;

    private void Confirm()
    {
        var plan = Build();
        if (plan is null)
        {
            _preview.Text = "列名与类型不能为空";
            return;
        }

        Close(plan);
    }

    private AddColumnPlan? Build()
    {
        var name = _name.Text?.Trim() ?? string.Empty;
        var type = _type.Text?.Trim() ?? string.Empty;
        if (name.Length == 0 || type.Length == 0)
        {
            return null;
        }

        var ddl = BuildDdl(name, type, _notNull.IsChecked == true, _default.Text?.Trim() ?? string.Empty);
        return new AddColumnPlan(name, type, _notNull.IsChecked == true, _default.Text?.Trim() ?? string.Empty, ddl);
    }

    internal string BuildDdl(string name, string type, bool notNull, string defaultValue) =>
        AddColumnDdlBuilder.Build(_dialect, _schema, _table, name, type, notNull, defaultValue);

    private void RefreshPreview()
    {
        var plan = Build();
        _preview.Text = plan?.Ddl ?? "列名与类型不能为空";
    }

    private static DockPanel Row(string label, Control control)
    {
        var text = new TextBlock
        {
            Text = label,
            FontSize = 12,
            Foreground = Palette.Muted,
            VerticalAlignment = VerticalAlignment.Center,
            Width = 72,
        };
        var row = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(text, Dock.Left);
        row.Children.Add(text);
        row.Children.Add(control);
        return row;
    }
}

/// <summary>加列 DDL 纯生成器：不依赖窗口实例，便于离线单测与自检复用。</summary>
internal static class AddColumnDdlBuilder
{
    public static string Build(
        SqlDialect dialect,
        string? schema,
        string table,
        string name,
        string type,
        bool notNull,
        string defaultValue)
    {
        var qualified = CopyAsSql.QualifiedInternal(schema, table, dialect);
        var clauses = new List<string> { CopyAsSql.Quote(name, dialect) + " " + type };
        if (notNull)
        {
            clauses.Add("NOT NULL");
        }

        if (defaultValue.Length > 0)
        {
            clauses.Add("DEFAULT " + defaultValue);
        }

        var addKeyword = dialect == SqlDialect.SqlServer ? "ADD" : "ADD COLUMN";
        return "ALTER TABLE " + qualified + " " + addKeyword + " " + string.Join(" ", clauses) + ";";
    }
}
