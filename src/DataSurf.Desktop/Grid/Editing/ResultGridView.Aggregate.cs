using System.Globalization;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Styling;
using DataSurf.Abstractions;
using DataSurf.Core.Results;
using DataSurf.Core.Results.GridParity;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Grid.View;

internal sealed partial class ResultGridView
{
    /// <summary>DataGrip 结果区底部的聚合浮层：按当前列统计行数、去重值、求和与极值。</summary>
    public bool AggregationVisible
    {
        get => _aggregateBar.IsVisible;
        set
        {
            ApplyAggregateBarVisible(value);
            UpdateAggregation();
        }
    }

    /// <summary>按启用态切换聚合浮层显隐与高度：收起时高度归零不留占位，展开时恢复自动高度。</summary>
    private void ApplyAggregateBarVisible(bool visible)
    {
        _aggregateBar.IsVisible = visible;
        _aggregateBar.Height = visible ? double.NaN : AggregateBarHiddenHeight;
        _aggregateBar.MinHeight = visible ? AggregateBarShownMinHeight : 0;
    }

    /// <summary>聚合条是否已经切到“全部列”模式；自检与菜单状态都读它。</summary>
    public bool AggregateAllEnabled => _aggregateAllColumns;

    /// <summary>聚合条当前文本；自检拿它断言多列统计确实写了进去。</summary>
    public string AggregationSummary => _aggregateText.Text ?? string.Empty;

    /// <summary>Console.TableResult.EnableAllAggregators：聚合条展开，并对每个可见列出一行统计。</summary>
    public void EnableAllAggregators()
    {
        _aggregateAllColumns = true;
        ApplyAggregateBarVisible(true);
        _aggregateText.VerticalAlignment = VerticalAlignment.Top;
        _aggregateText.Margin = new Thickness(10, 4, 10, 4);
        _aggregateLabel.VerticalAlignment = VerticalAlignment.Top;
        _aggregateLabel.Margin = new Thickness(10, 4, 0, 0);
        UpdateAggregation();
        StatusRequested?.Invoke(Ui.T("Grid Aggregate Enabled All"));
    }

    /// <summary>Console.TableResult.DisableAllAggregators：退回只统计当前列，聚合条本身不收起。</summary>
    public void DisableAllAggregators()
    {
        _aggregateAllColumns = false;
        _aggregateText.VerticalAlignment = VerticalAlignment.Center;
        _aggregateText.Margin = new Thickness(10, 0);
        _aggregateLabel.VerticalAlignment = VerticalAlignment.Center;
        _aggregateLabel.Margin = new Thickness(10, 0, 0, 0);
        UpdateAggregation();
        StatusRequested?.Invoke(Ui.T("Grid Aggregate Disabled All"));
    }

    private void UpdateAggregation()
    {
        if (!_aggregateBar.IsVisible)
        {
            return;
        }

        var result = _result;
        if (result is null || _rows.Count == 0)
        {
            _aggregateText.Text = Ui.T("Grid Aggregate No Rows");
            return;
        }

        var selected = _grid.SelectedItems?.OfType<DataRow>().ToList() ?? new List<DataRow>();
        var rows = selected.Count > 0 ? selected : _rows.ToList();

        if (_aggregateAllColumns)
        {
            var header = selected.Count > 0
                ? Ui.T("Grid Aggregate All Selected", rows.Count, _rows.Count)
                : Ui.T("Grid Aggregate All Rows", rows.Count);
            var lines = new List<string> { header };
            const int maxLines = 8;
            for (var i = 0; i < result.Columns.Count && i < maxLines; i++)
            {
                lines.Add(ColumnSummary(result, rows, i));
            }

            if (result.Columns.Count > maxLines)
            {
                lines.Add(Ui.T("Grid Aggregate More Columns Collapsed", result.Columns.Count - maxLines));
            }

            _aggregateText.Text = string.Join("\n", lines);
            return;
        }

        var column = _grid.CurrentColumn?.Tag is int index && index < result.Columns.Count ? index : -1;
        var counts = new List<string>
        {
            selected.Count > 0 ? Ui.T("Grid Aggregate Selected Rows", rows.Count, _rows.Count) : Ui.T("Grid Aggregate Row Count", rows.Count),
        };

        if (column < 0)
        {
            counts.Add(Ui.T("Grid Select Column To Aggregate"));
            _aggregateText.Text = string.Join("  ·  ", counts);
            return;
        }

        counts.Add(ColumnSummary(result, rows, column));
        _aggregateText.Text = string.Join("  ·  ", counts);
    }

    /// <summary>单列统计：非空、去重，数值列再加求和、平均、极值。列名带在返回串里。</summary>
    private string ColumnSummary(QueryResult result, IReadOnlyList<DataRow> rows, int column)
    {
        var values = rows.Select(row => row.Current(column)).ToList();
        var present = values.Where(static value => value is not null and not DBNull).ToList();
        var counts = new List<string>
        {
            Ui.T("Grid Aggregate Non Null", present.Count),
            Ui.T("Grid Aggregate Distinct", present.Select(Format).Distinct(StringComparer.Ordinal).Count()),
        };

        if (IsNumericColumn(result, column) && present.Count > 0)
        {
            var numbers = new List<decimal>();
            foreach (var value in present)
            {
                if (decimal.TryParse(Format(value), NumberStyles.Any, CultureInfo.InvariantCulture, out var number))
                {
                    numbers.Add(number);
                }
            }

            if (numbers.Count > 0)
            {
                counts.Add(Ui.T("Grid Aggregate Sum", FormatNumber(numbers.Sum())));
                counts.Add(Ui.T("Grid Aggregate Avg", FormatNumber(numbers.Sum() / numbers.Count)));
                counts.Add(Ui.T("Grid Aggregate Min", FormatNumber(numbers.Min())));
                counts.Add(Ui.T("Grid Aggregate Max", FormatNumber(numbers.Max())));
            }
        }

        return result.Columns[column].Name + "  ·  " + string.Join("  ·  ", counts);
    }

    private static string FormatNumber(decimal value) =>
        value.ToString("0.############", CultureInfo.InvariantCulture);

    /// <summary>修改单元格后重算聚合。</summary>
    public void RefreshAggregation() => UpdateAggregation();

    /// <summary>
    /// 状态栏右侧汇总：`SUM: &lt;和&gt;  &lt;单元&gt; 个单元  &lt;行&gt; 行`。
    /// 求和按当前选中列的非空数值；单元/行数随选列、选行实时变化。
    /// </summary>
    internal string StatusSummaryText()
    {
        var result = _result;
        if (result is null || _rows.Count == 0)
        {
            return string.Empty;
        }

        var selected = _grid.SelectedItems?.OfType<DataRow>().ToList() ?? new List<DataRow>();
        var rows = selected.Count > 0 ? selected : _rows.ToList();
        var column = CurrentOutputColumn;
        decimal? sum = null;
        if (column >= 0)
        {
            var stats = ValueAggregates.Compute(rows.Select(row => row.Current(column)).ToList(), Format);
            sum = stats.Sum;
        }

        var visibleColumns = _grid.Columns.Count(static column => column.IsVisible);
        var cells = selected.Count > 0 ? rows.Count * Math.Max(1, visibleColumns) : rows.Count;
        var sumText = sum.HasValue ? FormatNumber(sum.Value) : "0";
        return GridStatusText.Sum(sumText, cells, rows.Count);
    }

    /// <summary>把当前选中范围的 SUM 摘要推给状态栏右侧；选列/选行/载入后实时刷新。</summary>
    internal void EmitSummary() => SummaryRequested?.Invoke(StatusSummaryText());

    public IReadOnlyList<(string Value, int Count)> ValueCounts(int index, int max = 500)
    {
        if (_result is null || index >= _result.Columns.Count)
        {
            return [];
        }

        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var values in _result.Rows)
        {
            if (index >= values.Length)
            {
                continue;
            }

            var text = Format(values[index]);
            counts[text] = counts.TryGetValue(text, out var count) ? count + 1 : 1;
        }

        return counts
            .OrderBy(static pair => pair.Key, StringComparer.OrdinalIgnoreCase)
            .Take(max)
            .Select(static pair => (pair.Key, pair.Value))
            .ToArray();
    }

    public IReadOnlyList<string> DistinctValues(int index, int max = 50)
    {
        if (_result is null || index >= _result.Columns.Count)
        {
            return [];
        }

        var seen = new List<string>();
        var set = new HashSet<string>(StringComparer.Ordinal);
        foreach (var values in _result.Rows)
        {
            if (index >= values.Length)
            {
                continue;
            }

            var text = Format(values[index]);
            if (set.Add(text))
            {
                seen.Add(text);
                if (seen.Count >= max)
                {
                    break;
                }
            }
        }

        return seen;
    }

    internal string DebugGroupSummary()
    {
        var groups = GroupSummaryForTest();
        return groups.Length == 0
            ? "GROUPS n=0"
            : "GROUPS n=" + groups.Length + " top=" + groups[0].Value + "×" + groups[0].Count;
    }

    /// <summary>按某列分组，生成树形表节点；组内每行写成“#行号 列=值”一行。</summary>
    internal GridTreeWindow.Node[] BuildTreeNodes(int column)
    {
        if (_result is null || column < 0 || column >= _result.Columns.Count)
        {
            return Array.Empty<GridTreeWindow.Node>();
        }

        var visible = Enumerable.Range(0, _result.Columns.Count)
            .Where(index => index != column && IsColumnVisible(index))
            .ToArray();
        return _rows
            .GroupBy(row => Format(row.Current(column)), StringComparer.Ordinal)
            .OrderByDescending(group => group.Count())
            .ThenBy(group => group.Key, StringComparer.Ordinal)
            .Select(group => new GridTreeWindow.Node(
                group.Key,
                group.Count(),
                group.Take(500)
                    .Select(row => "#" + row.Number + "  " + string.Join(" · ", visible.Select(index =>
                        DisplayColumnNameAt(index) + "=" + Format(row.Current(index)))))
                    .ToArray()))
            .ToArray();
    }


    /// <summary>当前列的值分布，按次数倒序；只看当前可见行。</summary>
    public IReadOnlyList<(string Value, int Count, double Percent)> CurrentColumnFrequency()
    {
        var column = CurrentOutputColumn;
        if (column < 0 || _rows.Count == 0)
        {
            return Array.Empty<(string, int, double)>();
        }

        var total = _rows.Count;
        return _rows
            .Select(row => Format(row.Current(column)))
            .GroupBy(value => value, StringComparer.Ordinal)
            .Select(group => (Value: group.Key, Count: group.Count(), Percent: group.Count() * 100.0 / total))
            .OrderByDescending(item => item.Count)
            .ThenBy(item => item.Value, StringComparer.Ordinal)
            .ToArray();
    }

    public string FrequencyText()
    {
        var frequency = CurrentColumnFrequency();
        if (frequency.Count == 0)
        {
            return string.Empty;
        }

        var builder = new StringBuilder();
        builder.AppendLine(Ui.T("Grid Frequency Header"));
        foreach (var (value, count, percent) in frequency)
        {
            builder.Append(value).Append('\t').Append(count).Append('\t')
                .Append(percent.ToString("0.0", CultureInfo.InvariantCulture)).Append("%\t")
                .Append(new string('█', Math.Clamp((int)Math.Round(percent / 4), 1, 30)))
                .AppendLine();
        }

        return builder.ToString();
    }

    public string UniqueValuesText()
    {
        var column = CurrentOutputColumn;
        if (column < 0)
        {
            return string.Empty;
        }

        return string.Join(Environment.NewLine, _rows
            .Select(row => Format(row.Current(column)))
            .Distinct(StringComparer.Ordinal));
    }

    public string NonNullValuesText()
    {
        var column = CurrentOutputColumn;
        if (column < 0)
        {
            return string.Empty;
        }

        return string.Join(Environment.NewLine, _rows
            .Where(row => row.Current(column) is not null and not DBNull)
            .Select(row => Format(row.Current(column))));
    }

    public string NullRowNumbersText()
    {
        var column = CurrentOutputColumn;
        if (column < 0)
        {
            return string.Empty;
        }

        return string.Join(", ", _rows
            .Where(row => row.Current(column) is null or DBNull)
            .Select(row => row.Number));
    }

    private string CurrentColumnLengthStats()
    {
        var column = CurrentColumn();
        var lengths = _rows.Select(row => CellText(row, column).Length).ToArray();
        if (lengths.Length == 0)
        {
            return string.Empty;
        }

        return "count=" + lengths.Length + " min=" + lengths.Min() + " max=" + lengths.Max() +
               " avg=" + lengths.Average().ToString("0.##", CultureInfo.InvariantCulture);
    }

    private string CurrentColumnNullCount()
    {
        var column = CurrentColumn();
        return _rows.Count(row => row.Current(column) is null or DBNull).ToString(CultureInfo.InvariantCulture);
    }

    private string CurrentColumnDistinctCount()
    {
        var column = CurrentColumn();
        return _rows.Select(row => CellText(row, column)).Distinct(StringComparer.Ordinal).Count().ToString(CultureInfo.InvariantCulture);
    }

    private string CurrentCellLength()
    {
        var row = CurrentRow();
        return row is null ? "0" : CellText(row, CurrentColumn()).Length.ToString(CultureInfo.InvariantCulture);
    }

    private string CurrentColumnStatsJson()
    {
        var column = CurrentColumn();
        var values = _rows.Select(row => row.Current(column)).ToArray();
        return "{\"count\":" + values.Length +
               ",\"nulls\":" + values.Count(static value => value is null or DBNull) +
               ",\"distinct\":" + _rows.Select(row => CellText(row, column)).Distinct(StringComparer.Ordinal).Count() +
               "}";
    }

    private void ToggleAggregation()
    {
        AggregationVisible = !AggregationVisible;
        StatusRequested?.Invoke(AggregationVisible ? Ui.T("Grid Aggregate Bar Shown") : Ui.T("Grid Aggregate Bar Hidden"));
    }

    private async Task CopyAggregationAsync()
    {
        if (!AggregationVisible)
        {
            StatusRequested?.Invoke(Ui.T("Grid Aggregate Bar Hidden Before Copy"));
            return;
        }

        var text = _aggregateText.Text ?? string.Empty;
        if (text.Length == 0)
        {
            StatusRequested?.Invoke(Ui.T("Grid Aggregate Bar Empty"));
            return;
        }

        var ok = TopLevel.GetTopLevel(this) is Window owner && await ClipboardText.SetAsync(owner, text);
        StatusRequested?.Invoke(ok ? Ui.T("Grid Aggregate Result Copied") : Ui.T("Grid Clipboard Unavailable"));
    }

    /// <summary>Console.TableResult.CopyAggregator.Settings：把聚合条当前的口径抄成一行文本。</summary>
    private async Task CopyAggregatorSettingsAsync()
    {
        var scope = _aggregateAllColumns
            ? "columns=all"
            : "columns=" + (CurrentColumnIndex >= 0 && _result is not null && CurrentColumnIndex < _result.Columns.Count
                ? _result.Columns[CurrentColumnIndex].Name
                : "none");
        var text = "aggregate: " + scope + "; functions=count,distinct,sum,avg,min,max; scope=" +
                   (_grid.SelectedItems?.Count > 0 ? "selected" : "visible");
        var ok = TopLevel.GetTopLevel(this) is Window owner && await ClipboardText.SetAsync(owner, text);
        StatusRequested?.Invoke(ok ? Ui.T("Grid Aggregate Settings Copied") : Ui.T("Grid Clipboard Unavailable"));
    }

    /// <summary>Distinct 值计数窗：双击某个值就把本页过滤到该值。</summary>
    private async Task ShowGroupSummaryAsync()
    {
        var column = CurrentColumnIndex;
        if (column < 0 || _result is null)
        {
            StatusRequested?.Invoke(Ui.T("Grid Select Column Before Group"));
            return;
        }

        if (TopLevel.GetTopLevel(this) is not Window owner)
        {
            return;
        }

        var groups = GroupSummaryForTest();
        var picked = await GridGroupWindow.ShowAsync(owner, DisplayColumnNameAt(column), groups);
        if (picked is not null)
        {
            SetValueFilter(column, new[] { picked });
            StatusRequested?.Invoke(Ui.T("Grid Filter Show Only", ColumnNameAt(column), picked));
        }
    }

    /// <summary>当前结果里可以画图的数值列。</summary>
    public IReadOnlyList<(int Index, string Name)> NumericColumns()
    {
        if (_result is null)
        {
            return Array.Empty<(int, string)>();
        }

        var list = new List<(int, string)>();
        for (var index = 0; index < _result.Columns.Count; index++)
        {
            if (IsNumericColumn(_result, index))
            {
                list.Add((index, _result.Columns[index].Name));
            }
        }

        return list;
    }

    /// <summary>按当前可见行取某列数值，跳过 NULL 与非数值；最多取 limit 条。</summary>
    public IReadOnlyList<(string Label, double Value)> ChartBars(int column, int limit = 30)
    {
        var bars = new List<(string, double)>();
        if (_result is null || column < 0 || column >= _result.Columns.Count)
        {
            return bars;
        }

        foreach (var row in _rows)
        {
            if (bars.Count >= limit)
            {
                break;
            }

            var value = row.Current(column);
            if (value is null || value is DBNull)
            {
                continue;
            }

            try
            {
                bars.Add((row.Number.ToString(CultureInfo.InvariantCulture), System.Convert.ToDouble(value, CultureInfo.InvariantCulture)));
            }
            catch (Exception error) when (error is FormatException or InvalidCastException or OverflowException)
            {
                // 非数值单元格不参与图表
            }
        }

        return bars;
    }

    /// <summary>Console.TableResult.CloseChart：关掉挂在当前结果上的图表窗。</summary>
    public bool CloseChart()
    {
        var window = _chartWindow;
        if (window is null)
        {
            StatusRequested?.Invoke(Ui.T("Grid No Open Chart"));
            return false;
        }

        _chartWindow = null;
        window.Close();
        StatusRequested?.Invoke(Ui.T("Grid Chart Closed"));
        return true;
    }

    /// <summary>图表窗自己关掉时清掉引用，避免下次 CloseChart 去关一个已经销毁的窗。</summary>
    internal void OnChartClosed(GridChartWindow window)
    {
        if (ReferenceEquals(_chartWindow, window))
        {
            _chartWindow = null;
        }
    }

    internal void AttachChart(GridChartWindow window) => _chartWindow = window;

    internal bool HasChart => _chartWindow is not null;
}
