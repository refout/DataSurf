using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Text;
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using AvaloniaGrid = Avalonia.Controls.Grid;
using DataSurf.Abstractions;
using DataSurf.Core.Values;

namespace DataSurf.Desktop.Grid;

internal sealed partial class ResultGridView
{
    internal string DebugExtendedFormats()
    {
        if (_grid.ItemsSource is { } source && source.Cast<object>().Any())
        {
            _grid.SelectedIndex = 0;
        }

        var formats = ExtendedFormats();
        var filled = 0;
        string? sample = null;
        var empty = new List<string>();
        foreach (var (title, format) in formats)
        {
            var text = format();
            if (text.Length > 0)
            {
                filled++;
            }
            else
            {
                empty.Add(title);
            }

            sample ??= title + "=" + (text.Length > 40 ? text[..40].ReplaceLineEndings("|") : text.ReplaceLineEndings("|"));
        }

        var duplicates = formats.GroupBy(static format => format.Title).Count(group => group.Count() > 1);
        return "FILLED=" + filled + "/" + formats.Count + " EMPTY=" + string.Join(",", empty) +
               " DUP=" + duplicates + " SAMPLE=" + sample;
    }

    internal string DebugGridColumnOps()
    {
        DebugSelectFirstCell();
        FreezeThroughCurrent();
        var frozen = _grid.FrozenColumnCount;
        UnfreezeColumns();
        MoveCurrentColumn(1);
        var moved = string.Join(",", DisplayColumnNames);
        MoveCurrentColumn(-1);
        var restored = string.Join(",", DisplayColumnNames);
        SortLocal(0, descending: true);
        var sorted = DebugFirstRow();
        ClearLocalSort();
        var cleared = DebugFirstRow();
        DebugSelectFirstCell();
        var firstRow = CurrentRowNumber;
        GoToEdgeRow(last: true);
        var lastRow = CurrentRowNumber;
        GoToEdgeRow(last: false);
        var coordinate = CurrentCellCoordinate();
        var definition = CurrentColumnDefinition();
        FilterCurrentValue(exclude: false);
        var keep = VisibleRowCount;
        ClearAllFilters();
        DebugSelectFirstCell();
        FilterCurrentValue(exclude: true);
        var exclude = VisibleRowCount;
        ClearAllFilters();
        var all = VisibleRowCount;
        DebugSelectFirstCell();
        SelectCurrentColumn();
        var selected = SelectedRowIndexes.Count;
        return "FROZEN=" + frozen + " MOVED=" + moved + " RESTORED=" + restored +
               " SORTED=" + sorted + " CLEARED=" + cleared +
               " FIRST=" + firstRow + " LAST=" + lastRow + " COORD=" + coordinate + " DEF=" + definition +
               " KEEP=" + keep + " EXCLUDE=" + exclude + " ALL=" + all + " SELECTED=" + selected;
    }

    /// <summary>自检：撤销全部、插入 UUID、行数统计、聚合条开关与复制文本。</summary>
    internal string DebugGridActions()
    {
        if (_result is null)
        {
            return "ACTIONS no_result";
        }

        DebugSelectFirstCell();
        var before = EditCount;
        InsertRandomUuid();
        var afterUuid = EditCount;
        ReportRowCount();
        AggregationVisible = true;
        var shown = AggregationVisible;
        RefreshAggregation();
        var aggregate = (_aggregateText.Text ?? string.Empty).Length;
        RevertAllEdits();
        var afterRevert = EditCount;
        AggregationVisible = false;
        return "ACTIONS before=" + before + " uuid=" + afterUuid + " revert=" + afterRevert +
               " aggregateLen=" + aggregate + " aggShown=" + (shown ? 1 : 0) +
               " rows=" + _result.Rows.Count + " visible=" + _rows.Count;
    }

    internal string DebugMultiSort()
    {
        if (_result is null || _result.Columns.Count < 3)
        {
            return "MULTISORT no_columns";
        }

        SortLocal(1, descending: false);
        AddLocalSort(2, descending: true);
        var sample = string.Join(" | ", _rows.Take(3).Select(row =>
            Format(row.Current(0)) + "/" + Format(row.Current(1)) + "/" + Format(row.Current(2))));
        return "MULTISORT " + LocalSortText() + " SAMPLE=" + sample;
    }

    internal string DebugTreeTable()
    {
        var nodes = BuildTreeNodes(0);
        return nodes.Length == 0
            ? "TREE n=0"
            : "TREE n=" + nodes.Length + " first=" + nodes[0].Value + "×" + nodes[0].Count +
              " line=" + (nodes[0].Lines.Count > 0 ? nodes[0].Lines[0] : "-");
    }

    /// <summary>提取器数据：可见列、可见行的显示值，以及当前行位置。</summary>
    internal (string[] Columns, string[][] Rows, int Index) BuildExtractor()
    {
        if (_result is null)
        {
            return (Array.Empty<string>(), Array.Empty<string[]>(), 0);
        }

        var visible = Enumerable.Range(0, _result.Columns.Count).Where(IsColumnVisible).ToArray();
        var columns = visible.Select(DisplayColumnNameAt).ToArray();
        var rows = _rows.Select(row => visible.Select(index => Format(row.Current(index))).ToArray()).ToArray();
        var index = _rows.Count == 0 ? 0 : Math.Clamp(_grid.SelectedIndex, 0, _rows.Count - 1);
        return (columns, rows, index);
    }

    internal string DebugExtractor()
    {
        var (columns, rows, index) = BuildExtractor();
        return columns.Length == 0
            ? "EXTRACTOR empty"
            : "EXTRACTOR cols=" + columns.Length + " rows=" + rows.Length
              + " first=" + columns[0] + "=" + (rows.Length > 0 && rows[0].Length > 0 ? rows[0][0] : "-")
              + " index=" + (index + 1);
    }

    internal string DebugCellSql()
    {
        var column = CurrentOutputColumn;
        if (_result is null || column < 0 || _grid.SelectedIndex < 0 || _grid.SelectedIndex >= _rows.Count)
        {
            return "CELLSQL none";
        }

        var sql = SqlValue(_rows[_grid.SelectedIndex].Current(column));
        return "CELLSQL len=" + sql.Length + " text=" + sql;
    }

    internal string DebugCellWhere()
    {
        var where = CurrentCellWhere();
        return where.Length == 0 ? "CELLWHERE none" : "CELLWHERE len=" + where.Length + " text=" + where;
    }

    internal string DebugHideOtherColumns()
    {
        _grid.CurrentColumn = _grid.Columns.FirstOrDefault();
        HideOtherColumns();
        return "HIDECOLS visible=" + _grid.Columns.Count(column => column.IsVisible) + " total=" + _grid.Columns.Count;
    }

    internal void DebugSortCurrentColumn(bool descending) => SortCurrentColumn(descending);

    internal string DebugFirstRow() => _rows.Count == 0
        ? "empty"
        : string.Join("|", _rows[0].Values.Select(value => value?.ToString() ?? "NULL"));
}
