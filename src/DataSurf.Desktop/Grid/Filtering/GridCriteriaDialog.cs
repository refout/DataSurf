using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using DataSurf.Abstractions;
using DataSurf.Core.Results.GridParity;
using DataSurf.Core.Sql;
using DataSurf.Desktop.Localization;
using DataSurf.Desktop.Schema.Tree.Completion;
using DataSurf.Editor;

namespace DataSurf.Desktop.Grid.Filtering;

/// <summary>
/// 单列条件编辑结果：列、运算符与录入值；<paramref name="Expression"/> 为整行编译后的表达式。
/// <paramref name="IsCompound"/> 为 true 表示由多行谓词组合而成，下推 WHERE 时应退回本地筛选。
/// </summary>
internal sealed record GridCriteria(
    string Column,
    GridQueryBuilder.FilterOperator Op,
    string Value,
    string Expression,
    bool IsCompound = false);

/// <summary>
/// 条件编辑对话框：对标 DataGrip 结果集列头“编辑条件”。支持多行谓词，行间用 AND / OR 连接；
/// 每行值框既可只填值（沿用当前列与等值），也可录入完整谓词「列 运算符 值」覆盖列选择。
/// 提交后条件经共享 <see cref="ExpressionFilter"/> 求值，与全局筛选框同一套引擎，不另起解析逻辑。
/// </summary>
internal sealed class GridCriteriaDialog : Window
{
    /// <summary>值位样本候选上限：只取当前结果集该列去重值前 N 个，是样本而非全量。</summary>
    internal const int SampleValueLimit = 20;

    /// <summary>条件行数上限：超过即禁用添加并给出提示文案。</summary>
    internal const int MaxConditionRows = 8;

    private sealed class CriteriaRow
    {
        public ComboBox Connector = null!;
        public FilterCompletionBox Value = null!;
        public DockPanel Panel = null!;
    }

    private readonly string _column;
    private readonly IReadOnlyList<ColumnInfo> _columns;
    private readonly IReadOnlyList<object?[]>? _resultRows;
    private readonly List<CriteriaRow> _rows = new();
    private readonly StackPanel _rowsPanel;
    private readonly Button _addRow;
    private readonly TextBlock _limitHint;

    internal GridCriteriaDialog(
        string column,
        string currentValue,
        IReadOnlyList<ColumnInfo> columns,
        IReadOnlyList<object?[]>? rows = null)
    {
        _column = column;
        _columns = columns;
        _resultRows = rows;
        Title = "编辑条件 · " + column;
        Width = 460;
        Height = 300;
        CanResize = false;
        Background = Palette.Background;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        _rowsPanel = new StackPanel { Spacing = 6, Margin = new Thickness(0, 2, 0, 0) };

        _addRow = new Button
        {
            Content = Ui.T("Grid Criteria Add Condition"),
            MinWidth = 120,
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        _addRow.Click += (_, _) => AddRow(string.Empty);

        _limitHint = new TextBlock
        {
            FontSize = 11,
            Foreground = Palette.Faint,
            IsVisible = false,
        };

        AddRow(currentValue);

        var panel = new StackPanel { Spacing = 8, Margin = new Thickness(16, 16, 16, 8) };
        panel.Children.Add(_rowsPanel);
        panel.Children.Add(_addRow);
        panel.Children.Add(_limitHint);
        panel.Children.Add(new TextBlock
        {
            Text = Ui.T("Grid Criteria Hint"),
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

        Opened += (_, _) => _rows[0].Value.Focus();
        RefreshLimitState();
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

    /// <summary>仅供无头测试：首行值输入上挂的通用补全框。</summary>
    internal FilterCompletionBox ValueBoxForTest => _rows[0].Value;

    /// <summary>仅供无头测试：当前条件行数。</summary>
    internal int RowCountForTest => _rows.Count;

    /// <summary>仅供无头测试：指定行的值框原文。</summary>
    internal string RowValueForTest(int index) => _rows[index].Value.Text ?? string.Empty;

    /// <summary>仅供无头测试：写入指定行的值框原文。</summary>
    internal void SetRowValueForTest(int index, string value) => _rows[index].Value.Text = value;

    /// <summary>仅供无头测试：指定行连接符是否为 AND（false 为 OR）。</summary>
    internal bool RowConnectorIsAndForTest(int index) => _rows[index].Connector.SelectedIndex == 0;

    /// <summary>仅供无头测试：设置指定行连接符（true=AND，false=OR）。</summary>
    internal void SetRowConnectorForTest(int index, bool isAnd) =>
        _rows[index].Connector.SelectedIndex = isAnd ? 0 : 1;

    /// <summary>仅供无头测试：指定行连接符是否可见（首行不可见）。</summary>
    internal bool RowConnectorVisibleForTest(int index) => _rows[index].Connector.IsVisible;

    /// <summary>仅供无头测试：新增一行条件。</summary>
    internal void AddRowForTest() => AddRow(string.Empty);

    /// <summary>仅供无头测试：删除指定行；连接符随删除重新归位。</summary>
    internal void RemoveRowForTest(int index) => RemoveRow(index);

    /// <summary>仅供无头测试：添加按钮是否可用。</summary>
    internal bool AddRowButtonEnabledForTest => _addRow.IsEnabled;

    /// <summary>仅供无头测试：上限提示文案（未到上限时为空）。</summary>
    internal string LimitHintTextForTest => _limitHint.Text ?? string.Empty;

    /// <summary>仅供无头测试：按当前录入文本构建确认结果（不关窗）。</summary>
    internal GridCriteria BuildCriteriaForTest() => BuildCriteria();

    /// <summary>仅供无头测试：值位样本候选（未做前缀过滤的原始集合）。</summary>
    internal IReadOnlyList<CompletionItem> SampleCandidatesForTest() => SampleCandidates(_rows[0].Value);

    private void AddRow(string currentValue)
    {
        var connector = new ComboBox
        {
            ItemsSource = new[] { Ui.T("Grid Criteria Connector And"), Ui.T("Grid Criteria Connector Or") },
            SelectedIndex = 0,
            MinWidth = 72,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var value = new FilterCompletionBox(string.Empty) { Margin = new Thickness(0, 2, 0, 0) };
        value.CompletionSource = () => BuildCandidates(value);
        value.EnterPressed += (_, _) => Confirm();
        value.Text = currentValue;

        var remove = new Button
        {
            Content = "×",
            MinWidth = 28,
            VerticalAlignment = VerticalAlignment.Center,
            IsVisible = _rows.Count > 0,
        };
        var capturedIndex = _rows.Count;
        remove.Click += (_, _) => RemoveRow(capturedIndex);

        var rowPanel = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(connector, Dock.Left);
        DockPanel.SetDock(remove, Dock.Right);
        rowPanel.Children.Add(connector);
        rowPanel.Children.Add(remove);
        rowPanel.Children.Add(value);

        var row = new CriteriaRow { Connector = connector, Value = value, Panel = rowPanel };
        _rows.Add(row);
        _rowsPanel.Children.Add(rowPanel);
        connector.IsVisible = _rows.Count > 1;
        RefreshLimitState();
    }

    private void RemoveRow(int index)
    {
        if (index < 0 || index >= _rows.Count || _rows.Count <= 1)
        {
            return;
        }

        var removed = _rows[index];
        _rows.RemoveAt(index);
        _rowsPanel.Children.Remove(removed.Panel);

        // 删行后重新归位连接符：首行不显示连接符，其余行按顺序显示。
        for (var i = 0; i < _rows.Count; i++)
        {
            _rows[i].Connector.IsVisible = i > 0;
        }

        RefreshLimitState();
    }

    private void RefreshLimitState()
    {
        var atLimit = _rows.Count >= MaxConditionRows;
        _addRow.IsEnabled = !atLimit;
        _limitHint.IsVisible = atLimit;
        _limitHint.Text = atLimit ? Ui.T("Grid Criteria Limit Reached", MaxConditionRows) : string.Empty;
    }

    private IReadOnlyList<CompletionItem> BuildCandidates(FilterCompletionBox box)
    {
        if (_columns.Count <= 1)
        {
            return Array.Empty<CompletionItem>();
        }

        var names = _columns.Select(static column => column.Name).ToArray();
        var position = ExpressionFilter.DetectCompletionPosition(box.Text, names);
        return position switch
        {
            FilterCompletionPosition.Operator => OperatorCandidates(),
            FilterCompletionPosition.Value => SampleCandidates(box),
            _ => names.Select(static name => new CompletionItem(name, "column")).ToArray(),
        };
    }

    private IReadOnlyList<CompletionItem> SampleCandidates(FilterCompletionBox box)
    {
        var index = ResolveSampleColumnIndex(box);
        if (index < 0 || _resultRows is null)
        {
            return Array.Empty<CompletionItem>();
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        var items = new List<CompletionItem>();
        foreach (var row in _resultRows)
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

    private int ResolveSampleColumnIndex(FilterCompletionBox box)
    {
        var parsed = ExpressionFilter.Parse(box.Text, _columns);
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

    private GridCriteria BuildCriteria()
    {
        var texts = _rows
            .Select(static row => (row.Value.Text ?? string.Empty).Trim())
            .Where(static text => text.Length > 0)
            .ToArray();

        if (texts.Length == 0)
        {
            return new GridCriteria(_column, GridQueryBuilder.FilterOperator.Equal, string.Empty, string.Empty);
        }

        if (texts.Length == 1)
        {
            var raw = texts[0];
            var expression = ExpressionFilter.Parse(raw, _columns);
            if (expression.IsPredicate && expression.IsValid && expression.Clauses.Count > 0)
            {
                var condition = expression.Clauses[0].Condition;
                var columnName = _columns[condition.ColumnIndex].Name;
                var op = MapPredicateOperator(condition.Operator);
                return new GridCriteria(columnName, op, condition.Literal ?? string.Empty, raw);
            }

            return new GridCriteria(_column, GridQueryBuilder.FilterOperator.Equal, raw, raw);
        }

        var combined = texts[0];
        for (var i = 1; i < texts.Length; i++)
        {
            combined += _rows[i].Connector.SelectedIndex == 0 ? " AND " : " OR ";
            combined += texts[i];
        }

        var parsed = ExpressionFilter.Parse(combined, _columns);
        var first = parsed.Clauses.Count > 0 ? parsed.Clauses[0].Condition : null;
        var fallbackColumn = first is null ? _column : _columns[first.ColumnIndex].Name;
        var fallbackOp = first is null
            ? GridQueryBuilder.FilterOperator.Equal
            : MapPredicateOperator(first.Operator);
        var fallbackValue = first?.Literal ?? string.Empty;
        return new GridCriteria(fallbackColumn, fallbackOp, fallbackValue, combined, IsCompound: true);
    }

    private void Confirm()
    {
        var criteria = BuildCriteria();
        RecordToHistoryForTest(criteria);
        Close(criteria);
    }

    /// <summary>仅供无头测试：把确认结果记入共享筛选表达式历史（不关窗）。</summary>
    internal void RecordToHistoryForTest(GridCriteria criteria)
    {
        if (!string.IsNullOrWhiteSpace(criteria.Expression))
        {
            FilterHistoryStore.FilterExpression.Add(
                criteria.Expression,
                FilterHistoryStore.FilterExpressionHistoryLimit);
        }
    }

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
