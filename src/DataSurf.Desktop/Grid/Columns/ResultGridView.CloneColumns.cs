using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using AvaloniaGrid = Avalonia.Controls.Grid;

namespace DataSurf.Desktop.Grid.View;

internal sealed partial class ResultGridView
{
    private readonly List<CloneColumnModel> _clones = [];

    /// <summary>当前克隆列数量；原始结果列不计入。</summary>
    public int CloneColumnCount => _clones.Count;

    /// <summary>把当前列复制为一条同值克隆列，追加在末尾，原始列顺序保持不变。</summary>
    public void CloneCurrentColumn()
    {
        var source = CurrentOutputColumn;
        if (source < 0 || _result is null)
        {
            StatusRequested?.Invoke("先选中要克隆的列");
            return;
        }

        var rows = _result.Rows.Select(row => row.ToArray()).ToArray();
        var sourceName = _result.Columns[source].Name;
        var clone = CloneColumnModel.Snapshot(source, sourceName, rows);
        _clones.Add(clone);
        AddCloneColumn(clone, _clones.Count - 1);
        StatusRequested?.Invoke("已克隆列 " + sourceName + "（副本不影响原始列顺序）");
    }

    /// <summary>当前选中列是不是克隆列；原始列与空选中都返回 false。</summary>
    public bool CurrentColumnIsClone => TryGetCloneIndex(_grid.CurrentColumn, out _);

    /// <summary>删除当前选中的克隆列；选中原始列时不动原始列。</summary>
    public void RemoveCurrentCloneColumn()
    {
        if (!TryGetCloneIndex(_grid.CurrentColumn, out var index))
        {
            StatusRequested?.Invoke("当前列不是克隆列，原始列只能隐藏不能删除");
            return;
        }

        RemoveCloneColumn(index);
    }

    private void AddCloneColumn(CloneColumnModel clone, int cloneIndex)
    {
        var widest = clone.Values.Aggregate(0, (current, value) => Math.Max(current, Format(value).Length));
        var width = Math.Clamp(widest * 7.8 + 92, 110, 360);
        var header = new TextBlock
        {
            Text = clone.DisplayName,
            FontSize = 13,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
        };
        ToolTip.SetTip(header, "来自列 " + clone.SourceName);
        var column = new DataGridTemplateColumn
        {
            Header = header,
            Width = new DataGridLength(width),
            Tag = "clone:" + cloneIndex,
            CellTemplate = new FuncDataTemplate<DataRow>((row, _) => row is null ? new Panel() : BuildCloneCell(clone, row), true),
        };
        _grid.Columns.Add(column);
    }

    private Control BuildCloneCell(CloneColumnModel clone, DataRow row)
    {
        var text = new TextBlock
        {
            FontFamily = MonoFamily,
            VerticalAlignment = VerticalAlignment.Center,
            Text = Format(CloneValue(clone, row)),
            Foreground = Palette.Code,
            TextTrimming = TextTrimming.CharacterEllipsis,
        };
        return new AvaloniaGrid { Children = { text } };
    }

    private static object? CloneValue(CloneColumnModel clone, DataRow row)
    {
        var index = row.Number - 1;
        return index >= 0 && index < clone.Values.Length ? clone.Values[index] : null;
    }

    private bool TryGetCloneIndex(DataGridColumn? column, out int index)
    {
        if (column?.Tag is string tag && tag.StartsWith("clone:", StringComparison.Ordinal)
            && int.TryParse(tag["clone:".Length..], out index))
        {
            return true;
        }

        index = -1;
        return false;
    }

    private void RemoveCloneColumn(int index)
    {
        if (index < 0 || index >= _clones.Count)
        {
            return;
        }

        var column = _grid.Columns.FirstOrDefault(item =>
            item.Tag is string tag && tag == "clone:" + index);
        if (column is not null)
        {
            _grid.Columns.Remove(column);
        }

        var removed = _clones[index];
        _clones.RemoveAt(index);
        for (var next = index; next < _clones.Count; next++)
        {
            var shifted = _grid.Columns.FirstOrDefault(item =>
                item.Tag is string tag && tag == "clone:" + (next + 1));
            if (shifted is not null)
            {
                shifted.Tag = "clone:" + next;
            }
        }

        StatusRequested?.Invoke("已删除克隆列 " + removed.DisplayName);
    }

    internal int DebugCloneColumnCount() => _clones.Count;

    internal string DebugCloneColumnNames() =>
        string.Join("|", _clones.Select(clone => clone.DisplayName + "<=" + clone.SourceName));

    internal void DebugCloneCurrentColumn() => CloneCurrentColumn();

    internal void DebugRemoveCurrentClone() => RemoveCurrentCloneColumn();

    /// <summary>自检：定位到指定克隆列并选中首行。</summary>
    internal void DebugSelectClone(int cloneIndex)
    {
        var column = _grid.Columns.FirstOrDefault(item =>
            item.Tag is string tag && tag == "clone:" + cloneIndex);
        var position = column is null ? -1 : _grid.Columns.IndexOf(column);
        if (position >= 0)
        {
            SelectCell(0, position);
        }
    }
}
