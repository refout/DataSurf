using Avalonia.Controls;
using Avalonia.Layout;

namespace DataSurf.Desktop.Grid.View;

internal sealed partial class ResultGridView
{
    private readonly ColumnMarkerMap _markers = new();

    /// <summary>某列当前的语言标记；未标记返回空串。</summary>
    public string ColumnLanguage(int index) => _markers.GetLanguage(index);

    /// <summary>某列当前的编码标记；未标记返回空串。</summary>
    public string ColumnEncoding(int index) => _markers.GetEncoding(index);

    /// <summary>写入列语言标记；空串清空。表头后缀随之刷新。</summary>
    public void SetColumnLanguage(int index, string? language)
    {
        if (index < 0 || index >= ColumnCount)
        {
            return;
        }

        _markers.SetLanguage(index, language);
        RefreshColumnHeader(index);
        StatusRequested?.Invoke(string.IsNullOrWhiteSpace(language)
            ? "已清空列语言标记"
            : "列 " + ColumnNameAt(index) + " 标记为 " + language!.Trim().ToLowerInvariant());
    }

    /// <summary>写入列编码标记；空串清空。</summary>
    public void SetColumnEncoding(int index, string? encoding)
    {
        if (index < 0 || index >= ColumnCount)
        {
            return;
        }

        _markers.SetEncoding(index, encoding);
        RefreshColumnHeader(index);
        StatusRequested?.Invoke(string.IsNullOrWhiteSpace(encoding)
            ? "已清空列编码标记"
            : "列 " + ColumnNameAt(index) + " 编码标记为 " + encoding!.Trim().ToLowerInvariant());
    }

    /// <summary>表头语言后缀；没有标记时不加。</summary>
    private string MarkerSuffix(int index)
    {
        var language = _markers.GetLanguage(index);
        return language.Length == 0 ? string.Empty : " · " + language;
    }

    private void RefreshColumnHeader(int index)
    {
        var column = _grid.Columns.FirstOrDefault(item => item.Tag is int tag && tag == index);
        if (column is null || _result is null)
        {
            return;
        }

        var header = BuildHeader(index, DisplayColumnNameAt(index), _result.Columns[index].TypeName);
        if (header is Control headerControl)
        {
            headerControl.Width = column.Width.DisplayValue - 12;
            headerControl.HorizontalAlignment = HorizontalAlignment.Left;
        }

        column.Header = header;
    }

    internal string DebugColumnLanguage(int index) => _markers.GetLanguage(index);

    internal string DebugColumnEncoding(int index) => _markers.GetEncoding(index);

    internal void DebugSetColumnLanguage(int index, string language) => SetColumnLanguage(index, language);

    internal void DebugClearColumnLanguage(int index) => SetColumnLanguage(index, null);

    internal void DebugSetColumnEncoding(int index, string encoding) => SetColumnEncoding(index, encoding);

    internal void DebugClearColumnEncoding(int index) => SetColumnEncoding(index, null);
}
