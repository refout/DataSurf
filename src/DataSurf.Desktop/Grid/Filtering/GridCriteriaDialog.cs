using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using DataSurf.Abstractions;
using DataSurf.Core.Results.GridParity;
using DataSurf.Core.Sql;
using DataSurf.Desktop.Schema.Tree.Completion;
using DataSurf.Editor;

namespace DataSurf.Desktop.Grid.Filtering;

/// <summary>
/// 单列条件编辑结果：列、运算符与录入值；<paramref name="Expression"/> 为值框原文，
/// 非谓词时与 <paramref name="Value"/> 一致，谓词形态由共享表达式引擎解析。
/// </summary>
internal sealed record GridCriteria(
    string Column,
    GridQueryBuilder.FilterOperator Op,
    string Value,
    string Expression);

/// <summary>
/// 条件编辑对话框：对标 DataGrip 结果集列头“编辑条件”。值框既可只填值（沿用当前列与下拉运算符），
/// 也可录入完整谓词「列 运算符 值」覆盖列选择；提交后条件经共享 <see cref="ExpressionFilter"/> 求值，
/// 与全局筛选框同一套引擎，不另起解析逻辑。
/// </summary>
internal sealed class GridCriteriaDialog : Window
{
    /// <summary>值位样本候选上限：只取当前结果集该列去重值前 N 个，是样本而非全量。</summary>
    internal const int SampleValueLimit = 20;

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
    private readonly IReadOnlyList<ColumnInfo> _columns;
    private readonly IReadOnlyList<object?[]>? _rows;

    internal GridCriteriaDialog(
        string column,
        string currentValue,
        IReadOnlyList<ColumnInfo> columns,
        IReadOnlyList<object?[]>? rows = null)
    {
        _column = column;
        _columns = columns;
        _rows = rows;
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
        // 值框复用通用补全：列名位给列名、运算符位给运算符、值位给当前列去重样本前 N 个。
        _value = new FilterCompletionBox(string.Empty) { Margin = new Thickness(0, 2, 0, 0) };
        _value.CompletionSource = BuildCandidates;
        _value.Text = currentValue;
        // 浮层关闭时回车走默认确认，与原裸 TextBox 的 IsDefault 行为一致。
        _value.EnterPressed += (_, _) => Confirm();

        var panel = new StackPanel { Spacing = 8, Margin = new Thickness(16, 16, 16, 8) };
        panel.Children.Add(Row("运算符", _operator));
        panel.Children.Add(Row("值", _value));
        panel.Children.Add(new TextBlock
        {
            Text = "可只填值沿用当前列，或录入「列 运算符 值」覆盖列；样本仅当前结果集前 20 个去重值。",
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
        root.Children.Add(panel);
        Content = root;

        Opened += (_, _) => _value.Focus();
    }

    public static Task<GridCriteria?> ShowAsync(
        Window owner,
        string column,
        string currentValue,
        QueryResult? result) =>
        new GridCriteriaDialog(
                column,
                currentValue,
                result?.Columns ?? Array.Empty<ColumnInfo>(),
                result?.Rows)
            .ShowDialog<GridCriteria?>(owner);

    /// <summary>仅供无头测试：值输入上挂的通用补全框。</summary>
    internal FilterCompletionBox ValueBoxForTest => _value;

    /// <summary>仅供无头测试：按当前录入文本构建确认结果（不关窗）。</summary>
    internal GridCriteria BuildCriteriaForTest() => BuildCriteria();

    /// <summary>仅供无头测试：值位样本候选（未做前缀过滤的原始集合）。</summary>
    internal IReadOnlyList<CompletionItem> SampleCandidatesForTest() => SampleCandidates();

    private IReadOnlyList<CompletionItem> BuildCandidates()
    {
        if (_columns.Count <= 1)
        {
            return Array.Empty<CompletionItem>();
        }

        var names = _columns.Select(static column => column.Name).ToArray();
        var position = ExpressionFilter.DetectCompletionPosition(_value.Text, names);
        return position switch
        {
            FilterCompletionPosition.Operator => OperatorCandidates(),
            FilterCompletionPosition.Value => SampleCandidates(),
            _ => names.Select(static name => new CompletionItem(name, "column")).ToArray(),
        };
    }

    private IReadOnlyList<CompletionItem> SampleCandidates()
    {
        var index = ResolveSampleColumnIndex();
        if (index < 0 || _rows is null)
        {
            return Array.Empty<CompletionItem>();
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        var items = new List<CompletionItem>();
        foreach (var row in _rows)
        {
            if (index >= row.Length)
            {
                continue;
            }

            var text = FormatSampleCell(row[index]);
            if (text.Length == 0 || !seen.Add(text))
            {
                continue;
            }

            items.Add(new CompletionItem(text, "value"));
            if (items.Count >= SampleValueLimit)
            {
                break;
            }
        }

        return items;
    }

    private int ResolveSampleColumnIndex()
    {
        var parsed = ExpressionFilter.Parse(_value.Text, _columns);
        if (parsed.IsPredicate && parsed.IsValid && parsed.Clauses.Count > 0)
        {
            var clauseIndex = parsed.Clauses[0].Condition.ColumnIndex;
            if (clauseIndex >= 0 && clauseIndex < _columns.Count)
            {
                return clauseIndex;
            }
        }

        for (var i = 0; i < _columns.Count; i++)
        {
            if (_columns[i].Name.Equals(_column, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        return -1;
    }

    private static string FormatSampleCell(object? value) => value switch
    {
        null => string.Empty,
        DBNull => string.Empty,
        bool flag => flag ? "true" : "false",
        _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty,
    };

    private static IReadOnlyList<CompletionItem> OperatorCandidates() =>
    [
        new CompletionItem("=", "keyword"),
        new CompletionItem("!=", "keyword"),
        new CompletionItem("<>", "keyword"),
        new CompletionItem(">", "keyword"),
        new CompletionItem(">=", "keyword"),
        new CompletionItem("<", "keyword"),
        new CompletionItem("<=", "keyword"),
        new CompletionItem("LIKE", "keyword"),
        new CompletionItem("NOT LIKE", "keyword"),
        new CompletionItem("IS NULL", "keyword"),
        new CompletionItem("IS NOT NULL", "keyword"),
    ];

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

    private GridCriteria BuildCriteria()
    {
        var raw = (_value.Text ?? string.Empty).Trim();
        var expression = ExpressionFilter.Parse(raw, _columns);
        if (expression.IsPredicate && expression.IsValid && expression.Clauses.Count > 0)
        {
            var condition = expression.Clauses[0].Condition;
            var columnName = _columns[condition.ColumnIndex].Name;
            var op = MapPredicateOperator(condition.Operator);
            return new GridCriteria(columnName, op, condition.Literal ?? string.Empty, raw);
        }

        var fallback = Operators[_operator.SelectedIndex < 0 ? 0 : _operator.SelectedIndex].Op;
        return new GridCriteria(_column, fallback, raw, raw);
    }

    private void Confirm() => Close(BuildCriteria());

    private static GridQueryBuilder.FilterOperator MapPredicateOperator(PredicateOperator op) => op switch
    {
        PredicateOperator.NotEqual => GridQueryBuilder.FilterOperator.NotEqual,
        PredicateOperator.Greater => GridQueryBuilder.FilterOperator.GreaterThan,
        PredicateOperator.GreaterOrEqual => GridQueryBuilder.FilterOperator.GreaterOrEqual,
        PredicateOperator.Less => GridQueryBuilder.FilterOperator.LessThan,
        PredicateOperator.LessOrEqual => GridQueryBuilder.FilterOperator.LessOrEqual,
        PredicateOperator.Like or PredicateOperator.NotLike => GridQueryBuilder.FilterOperator.Like,
        _ => GridQueryBuilder.FilterOperator.Equal,
    };
}
