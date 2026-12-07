using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using DataSurf.Core.Results;
using DataSurf.Core.Results.GridParity;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Shell.Settings;

internal sealed partial class SettingsWindow
{
    private ComboBox _gridRowHeight = null!;

    private Control BuildGridExportPage() => Page(
        BuildGridCard(),
        BuildValueEditorCard(),
        BuildExportCard());

    private static readonly FloatingPagingDock[] PagingPositionChoices =
    [
        FloatingPagingDock.GridCenter,
        FloatingPagingDock.GridLeft,
        FloatingPagingDock.GridRight,
        FloatingPagingDock.EditorToolbar,
    ];

    private static readonly int[] PageSizeChoices = [1, 4, 10, 100, 500, 1000, GridPageSize.All];

    private Control BuildGridCard()
    {
        _gridRowHeight = Choice(new[] { "24", "28", "32", "36" }, GridHeightIndex(_draft.GridRowHeight));
        _host.GridRowHeightField = _gridRowHeight;
        _gridRowHeight.SelectionChanged += (_, _) =>
        {
            _draft.GridRowHeight = _gridRowHeight.SelectedIndex switch
            {
                0 => 24,
                2 => 32,
                3 => 36,
                _ => 28,
            };
            if (_host.DensityField is not null)
            {
                _host.DensityField.SelectedIndex = DensityIndex(_draft.GridRowHeight);
            }

            MarkDirty();
        };

        var gridFontSize = Choice(new[] { "11", "12", "13", "14" }, Math.Clamp((int)Math.Round(_draft.GridFontSize) - 11, 0, 3));
        gridFontSize.SelectionChanged += (_, _) =>
        {
            _draft.GridFontSize = 11 + Math.Clamp(gridFontSize.SelectedIndex, 0, 3);
            MarkDirty();
        };

        // DG 未勾选「使用自定义字体」时的默认字体参考：只读灰显，不参与实际字体切换（台账 D28 #10）。
        var defaultFontFamily = new TextBlock
        {
            Text = GridFontDefaultSpec.FamilyDisplay,
            Foreground = Palette.Faint,
            VerticalAlignment = VerticalAlignment.Center,
            IsEnabled = false,
            Margin = new Thickness(4, 0),
        };
        var defaultLineHeight = new TextBlock
        {
            Text = GridFontDefaultSpec.LineHeightDisplay,
            Foreground = Palette.Faint,
            VerticalAlignment = VerticalAlignment.Center,
            IsEnabled = false,
            Margin = new Thickness(4, 0),
        };

        var historySize = Choice(new[] { "5", "10", "20", "50" }, HistorySizeIndex(_draft.FilterHistorySize));
        historySize.SelectionChanged += (_, _) =>
        {
            _draft.FilterHistorySize = HistorySizeValue(historySize.SelectedIndex);
            MarkDirty();
        };

        var pagingPosition = Choice(
            PagingPositionChoices.Select(PagingPositionLabel).ToArray(),
            PagingPositionIndex(_draft.PagingControlPosition));
        pagingPosition.SelectionChanged += (_, _) =>
        {
            var index = Math.Clamp(pagingPosition.SelectedIndex, 0, PagingPositionChoices.Length - 1);
            _draft.PagingControlPosition = ResultGridView.SettingFromDock(PagingPositionChoices[index]);
            MarkDirty();
        };

        var defaultPageSize = Choice(
            PageSizeChoices.Select(PageSizeChoiceLabel).ToArray(),
            PageSizeIndex(_draft.DefaultPageSize));
        defaultPageSize.SelectionChanged += (_, _) =>
        {
            var index = Math.Clamp(defaultPageSize.SelectedIndex, 0, PageSizeChoices.Length - 1);
            _draft.DefaultPageSize = PageSizeChoices[index];
            MarkDirty();
        };

        return Card(Ui.T("Result Grid Card"),
            RegisterRow(GridExportPageKey, Ui.T("Row Height"), _gridRowHeight, "gridRowHeight",
                new[] { "row height", "grid" }),
            RegisterRow(GridExportPageKey, Ui.T("Grid Font Size"), gridFontSize, "gridFontSize",
                new[] { "font size", "grid font" }),
            RegisterRow(GridExportPageKey, Ui.T("Font Family"), defaultFontFamily, null,
                new[] { "font family", "grid font", "default" }),
            RegisterRow(GridExportPageKey, Ui.T("Line Height"), defaultLineHeight, null,
                new[] { "line height", "grid font", "default" }),
            RegisterRow(GridExportPageKey, Ui.T("Filter History Size"), historySize, null,
                new[] { "filter", "history", "size", "order by" }),
            RegisterRow(GridExportPageKey, Ui.T("Grid Paging Position"), pagingPosition, "pagingControlPosition",
                new[] { "paging", "position", "pagination" }),
            RegisterRow(GridExportPageKey, Ui.T("Grid Default Page Size"), defaultPageSize, "defaultPageSize",
                new[] { "page size", "rows", "paging" }));
    }

    private static string PagingPositionLabel(FloatingPagingDock dock) => dock switch
    {
        FloatingPagingDock.GridCenter => Ui.T("Grid Floating Bar Dock Grid Center"),
        FloatingPagingDock.GridRight => Ui.T("Grid Floating Bar Dock Grid Right"),
        FloatingPagingDock.EditorToolbar => Ui.T("Grid Floating Bar Dock Editor Toolbar"),
        _ => Ui.T("Grid Floating Bar Dock Grid Left"),
    };

    private static int PagingPositionIndex(string position) =>
        Math.Max(0, Array.IndexOf(PagingPositionChoices, ResultGridView.DockFromSetting(position)));

    private static string PageSizeChoiceLabel(int size) =>
        size == GridPageSize.All
            ? Ui.T("Grid Page Size All")
            : size.ToString("N0", CultureInfo.InvariantCulture).Replace(",", " ");

    private static int PageSizeIndex(int size)
    {
        var index = Array.IndexOf(PageSizeChoices, size);
        return index >= 0 ? index : 4;
    }

    private static int HistorySizeIndex(int size) => size switch
    {
        <= 5 => 0,
        <= 10 => 1,
        <= 20 => 2,
        _ => 3,
    };

    private static int HistorySizeValue(int index) => index switch
    {
        0 => 5,
        1 => 10,
        2 => 20,
        _ => 50,
    };

    private Control BuildValueEditorCard()
    {
        var valueEditorWrap = Check(Ui.T("Value Editor Wrap"), _draft.ValueEditorWrap);
        valueEditorWrap.IsCheckedChanged += (_, _) =>
        {
            _draft.ValueEditorWrap = valueEditorWrap.IsChecked == true;
            MarkDirty();
        };
        var valueEditorWrapRow = RegisterCheck(GridExportPageKey, valueEditorWrap, new[] { "value editor", "wrap" });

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

        var binaryDisplay = Choice(new[] { Ui.T("Hexadecimal"), "Base64", Ui.T("Decimal") }, BinaryIndex(_draft.BinaryDisplay));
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

        return Card(Ui.T("Value Editor Card"),
            valueEditorWrapRow,
            RegisterRow(GridExportPageKey, Ui.T("Max Lines"), maxLines, null,
                new[] { "value editor", "max lines" }),
            RegisterRow(GridExportPageKey, Ui.T("Null Display"), nullDisplay, null,
                new[] { "null", "null display" }),
            RegisterRow(GridExportPageKey, Ui.T("Binary Display"), binaryDisplay, null,
                new[] { "binary", "blob" }));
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

        var exportEncoding = Choice(new[] { "UTF-8", Ui.T("UTF-8 BOM"), "UTF-16 LE" }, ExportEncodingIndex(_draft.ExportEncoding));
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

        return Card(Ui.T("Export Card"),
            RegisterRow(GridExportPageKey, Ui.T("Default Format"), exportFormat, "exportFormat",
                new[] { "export", "format" }),
            RegisterRow(GridExportPageKey, Ui.T("Encoding"), exportEncoding, "exportEncoding",
                new[] { "export", "encoding" }));
    }

    private static int DensityIndex(int rowHeight) => rowHeight switch
    {
        <= 24 => 0,
        <= 28 => 1,
        _ => 2,
    };

    private static int GridHeightIndex(int rowHeight) => rowHeight switch
    {
        <= 24 => 0,
        <= 28 => 1,
        32 => 2,
        _ => 3,
    };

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
