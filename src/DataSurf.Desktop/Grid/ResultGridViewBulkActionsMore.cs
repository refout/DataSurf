using Avalonia.Controls;

namespace DataSurf.Desktop;

internal sealed partial class ResultGridView
{
    public void GoToFirstRow() => FocusRow(0);

    public void GoToLastRow() => FocusRow(_rows.Count - 1);

    public void GoToNextRow() => FocusRow(Math.Max(0, _grid.SelectedIndex) + 1);

    public void GoToPreviousRow() => FocusRow(Math.Max(0, _grid.SelectedIndex) - 1);

    public void GoToFirstColumn() => FocusColumn(0);

    public void GoToLastColumn() => FocusColumn(_grid.Columns.Count - 1);

    public void GoToNextColumn() => FocusColumn(Math.Max(0, _grid.Columns.IndexOf(_grid.CurrentColumn!)) + 1);

    public void GoToPreviousColumn() => FocusColumn(Math.Max(0, _grid.Columns.IndexOf(_grid.CurrentColumn!)) - 1);

    public string CurrentCellText() => TryGetCurrentCell(out _, out var value) ? Format(value) : string.Empty;

    public string CurrentRowText()
    {
        var row = CurrentRow();
        return row is null
            ? string.Empty
            : string.Join("\t", Enumerable.Range(0, _result!.Columns.Count).Select(column => Format(row.Current(column))));
    }

    public string CurrentColumnText()
    {
        var column = CurrentOutputColumn;
        return column < 0
            ? string.Empty
            : string.Join(Environment.NewLine, _rows.Select(row => Format(row.Current(column))));
    }

    public string ColumnNamesText() => string.Join("\t", _result?.Columns.Select(column => column.Name) ?? []);

    public string SelectedRowNumbersText() =>
        string.Join(", ", _grid.SelectedItems?.OfType<DataRow>().Select(row => row.Number) ?? []);

    public string CurrentCoordinateText()
    {
        var column = CurrentOutputColumn;
        var row = _grid.SelectedIndex;
        return column < 0 || row < 0 || _result is null
            ? string.Empty
            : _result.Columns[column].Name + "[" + _rows[row].Number + "]";
    }

    private void FocusRow(int index)
    {
        if (_rows.Count == 0)
        {
            return;
        }

        var target = Math.Clamp(index, 0, _rows.Count - 1);
        _grid.SelectedIndex = target;
        _grid.ScrollIntoView(_rows[target], _grid.CurrentColumn!);
        StatusRequested?.Invoke("第 " + _rows[target].Number + " 行");
    }

    private void FocusColumn(int index)
    {
        if (_grid.Columns.Count == 0)
        {
            return;
        }

        var target = Math.Clamp(index, 0, _grid.Columns.Count - 1);
        _grid.CurrentColumn = _grid.Columns[target];
        if (_rows.Count > 0)
        {
            _grid.ScrollIntoView(_rows[Math.Max(0, _grid.SelectedIndex)], _grid.Columns[target]);
        }

        StatusRequested?.Invoke("第 " + (target + 1) + " 列");
    }
}
