using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using DataSurf.Core.Sql;
using DataSurf.Desktop.Schema.Tree.Completion;
using DataSurf.Editor;

namespace DataSurf.Desktop.Grid.Filtering;

/// <summary>单列条件编辑结果：列、运算符与录入值（文本原样交回，由外壳按方言拼字面量）。</summary>
internal sealed record GridCriteria(string Column, GridQueryBuilder.FilterOperator Op, string Value);

/// <summary>
/// 条件编辑对话框：对标 DataGrip 结果集列头“编辑条件”。选运算符、录入值，
/// 确认后外壳优先把条件下推成 WHERE；定位不到目标表时退回本地包含筛选。
/// </summary>
internal sealed class GridCriteriaDialog : Window
{
    private static readonly (string Label, GridQueryBuilder.FilterOperator Op)[] Operators =
    [
        ("等于  =", GridQueryBuilder.FilterOperator.Equal),
        ("不等于  <>", GridQueryBuilder.FilterOperator.NotEqual),
        ("包含  like", GridQueryBuilder.FilterOperator.Like),
        ("大于  >", GridQueryBuilder.FilterOperator.GreaterThan),
        ("小于  <", GridQueryBuilder.FilterOperator.LessThan),
        ("大于等于  >=", GridQueryBuilder.FilterOperator.GreaterOrEqual),
        ("小于等于  <=", GridQueryBuilder.FilterOperator.LessOrEqual),
    ];

    private readonly ComboBox _operator;
    private readonly FilterCompletionBox _value;
    private readonly string _column;
    private readonly IReadOnlyList<string> _columns;

    internal GridCriteriaDialog(string column, string currentValue, IReadOnlyList<string> columns)
    {
        _column = column;
        _columns = columns;
        Title = "编辑条件 · " + column;
        Width = 420;
        Height = 220;
        CanResize = false;
        Background = Palette.Background;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        _operator = new ComboBox
        {
            ItemsSource = Operators.Select(static entry => entry.Label).ToArray(),
            SelectedIndex = 0,
            Margin = new Thickness(0, 2, 0, 0),
        };
        // 值框复用通用补全：候选来自当前结果集列名；列名 ≤1 时没有可补全对象，不出浮层。
        _value = new FilterCompletionBox(string.Empty) { Margin = new Thickness(0, 2, 0, 0) };
        _value.CompletionSource = BuildCandidates;
        _value.Text = currentValue;
        // 浮层关闭时回车走默认确认，与原裸 TextBox 的 IsDefault 行为一致。
        _value.EnterPressed += (_, _) => Confirm();

        var rows = new StackPanel { Spacing = 8, Margin = new Thickness(16, 16, 16, 8) };
        rows.Children.Add(Row("运算符", _operator));
        rows.Children.Add(Row("值", _value));
        rows.Children.Add(new TextBlock
        {
            Text = "包含按大小写不敏感匹配；确认后优先下推为 SQL WHERE。",
            FontSize = 11,
            Foreground = Palette.Faint,
        });

        var ok = new Button { Content = "筛选", MinWidth = 88, IsDefault = true };
        ok.Click += (_, _) => Confirm();
        var cancel = new Button { Content = "取消", MinWidth = 80, IsCancel = true };
        cancel.Click += (_, _) => Close(null);
        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(16, 0, 16, 16),
            Children = { ok, cancel },
        };

        var root = new DockPanel();
        DockPanel.SetDock(actions, Dock.Bottom);
        root.Children.Add(actions);
        root.Children.Add(rows);
        Content = root;

        Opened += (_, _) => _value.Focus();
    }

    public static Task<GridCriteria?> ShowAsync(
        Window owner,
        string column,
        string currentValue,
        IReadOnlyList<string> columns) =>
        new GridCriteriaDialog(column, currentValue, columns).ShowDialog<GridCriteria?>(owner);

    /// <summary>仅供无头测试：值输入上挂的通用补全框。</summary>
    internal FilterCompletionBox ValueBoxForTest => _value;

    private IReadOnlyList<CompletionItem> BuildCandidates() =>
        _columns.Count <= 1
            ? Array.Empty<CompletionItem>()
            : _columns.Select(static name => new CompletionItem(name, "column")).ToArray();

    private static DockPanel Row(string label, Control control)
    {
        var text = new TextBlock
        {
            Text = label,
            FontSize = 12,
            Foreground = Palette.Muted,
            VerticalAlignment = VerticalAlignment.Center,
            Width = 96,
        };
        var row = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(text, Dock.Left);
        row.Children.Add(text);
        row.Children.Add(control);
        return row;
    }

    private void Confirm()
    {
        var op = Operators[_operator.SelectedIndex < 0 ? 0 : _operator.SelectedIndex].Op;
        Close(new GridCriteria(_column, op, _value.Text));
    }
}
