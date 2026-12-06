using Avalonia.Controls;

namespace DataSurf.Desktop.Shell;

internal sealed partial class SettingsWindow
{
    private ComboBox _gridRowHeight = null!;

    private Control BuildGridExportPage() => Page(
        BuildGridCard(),
        BuildValueEditorCard(),
        BuildExportCard());

    private Control BuildGridCard()
    {
        _gridRowHeight = Choice(new[] { "24", "28", "32", "36" }, GridHeightIndex(_draft.GridRowHeight));
        _gridRowHeight.SelectionChanged += (_, _) =>
        {
            _draft.GridRowHeight = _gridRowHeight.SelectedIndex switch
            {
                0 => 24,
                2 => 32,
                3 => 36,
                _ => 28,
            };
            if (_density is not null)
            {
                _density.SelectedIndex = DensityIndex(_draft.GridRowHeight);
            }

            MarkDirty();
        };

        var gridFontSize = Choice(new[] { "11", "12", "13", "14" }, Math.Clamp((int)Math.Round(_draft.GridFontSize) - 11, 0, 3));
        gridFontSize.SelectionChanged += (_, _) =>
        {
            _draft.GridFontSize = 11 + Math.Clamp(gridFontSize.SelectedIndex, 0, 3);
            MarkDirty();
        };

        return Card("结果网格",
            RegisterRow(GridExportPageKey, "行高", _gridRowHeight, "gridRowHeight",
                new[] { "行高", "网格", "row height" }),
            RegisterRow(GridExportPageKey, "字号", gridFontSize, "gridFontSize",
                new[] { "字号", "网格", "grid font" }));
    }

    private Control BuildValueEditorCard()
    {
        var valueEditorWrap = Check("值编辑器自动换行", _draft.ValueEditorWrap);
        valueEditorWrap.IsCheckedChanged += (_, _) =>
        {
            _draft.ValueEditorWrap = valueEditorWrap.IsChecked == true;
            MarkDirty();
        };
        var valueEditorWrapRow = RegisterCheck(GridExportPageKey, valueEditorWrap, new[] { "值编辑器", "换行", "wrap" });

        var maxLines = Choice(new[] { "5", "10", "20", "50", "100" }, MaxLinesIndex(_draft.ValueEditorMaxLines));
        maxLines.SelectionChanged += (_, _) =>
        {
            _draft.ValueEditorMaxLines = MaxLinesValue(maxLines.SelectedIndex);
            MarkDirty();
        };

        var nullDisplay = TextBoxInput(_draft.NullDisplay);
        nullDisplay.TextChanged += (_, _) =>
        {
            var raw = nullDisplay.Text?.Trim() ?? string.Empty;
            _draft.NullDisplay = string.IsNullOrEmpty(raw) ? "NULL" : raw;
            MarkDirty();
        };

        var binaryDisplay = Choice(new[] { "十六进制", "Base64", "十进制" }, BinaryIndex(_draft.BinaryDisplay));
        binaryDisplay.SelectionChanged += (_, _) =>
        {
            _draft.BinaryDisplay = binaryDisplay.SelectedIndex switch
            {
                1 => "base64",
                2 => "decimal",
                _ => "hex",
            };
            MarkDirty();
        };

        return Card("值编辑器",
            valueEditorWrapRow,
            RegisterRow(GridExportPageKey, "最大行数", maxLines, null,
                new[] { "值编辑器", "行数", "max lines" }),
            RegisterRow(GridExportPageKey, "NULL 显示", nullDisplay, null,
                new[] { "NULL", "空值", "null display" }),
            RegisterRow(GridExportPageKey, "二进制显示", binaryDisplay, null,
                new[] { "二进制", "binary", "blob" }));
    }

    private Control BuildExportCard()
    {
        var exportFormat = Choice(new[] { "CSV", "XLSX", "JSON", "INSERT" }, ExportFormatIndex(_draft.ExportFormat));
        exportFormat.SelectionChanged += (_, _) =>
        {
            _draft.ExportFormat = exportFormat.SelectedIndex switch
            {
                1 => "xlsx",
                2 => "json",
                3 => "insert",
                _ => "csv",
            };
            MarkDirty();
        };

        var exportEncoding = Choice(new[] { "UTF-8", "UTF-8 带 BOM", "UTF-16 LE" }, ExportEncodingIndex(_draft.ExportEncoding));
        exportEncoding.SelectionChanged += (_, _) =>
        {
            _draft.ExportEncoding = exportEncoding.SelectedIndex switch
            {
                1 => "utf-8-bom",
                2 => "utf-16",
                _ => "utf-8",
            };
            MarkDirty();
        };

        return Card("导出",
            RegisterRow(GridExportPageKey, "默认格式", exportFormat, "exportFormat",
                new[] { "导出", "格式", "export", "format" }),
            RegisterRow(GridExportPageKey, "编码", exportEncoding, "exportEncoding",
                new[] { "导出", "编码", "encoding" }));
    }

    private static int MaxLinesIndex(int lines) => lines switch
    {
        <= 5 => 0,
        <= 10 => 1,
        <= 20 => 2,
        <= 50 => 3,
        _ => 4,
    };

    private static int MaxLinesValue(int index) => index switch
    {
        0 => 5,
        1 => 10,
        2 => 20,
        3 => 50,
        _ => 100,
    };

    private static int BinaryIndex(string binary) => binary.ToLowerInvariant() switch
    {
        "base64" => 1,
        "decimal" => 2,
        _ => 0,
    };

    private static int ExportFormatIndex(string format) => format.ToLowerInvariant() switch
    {
        "xlsx" => 1,
        "json" => 2,
        "insert" => 3,
        _ => 0,
    };

    private static int ExportEncodingIndex(string encoding) => encoding.ToLowerInvariant() switch
    {
        "utf-8-bom" => 1,
        "utf-16" => 2,
        _ => 0,
    };
}
