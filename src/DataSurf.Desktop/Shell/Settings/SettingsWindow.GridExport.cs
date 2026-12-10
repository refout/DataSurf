using System.Diagnostics;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using DataSurf.Core.Results;
using DataSurf.Core.Results.GridParity;
using DataSurf.Core.Values;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Shell.Settings;

internal sealed partial class SettingsWindow
{
    private ComboBox _gridRowHeight = null!;
    private ComboBox _gridFontSize = null!;
    private CheckBox _valueEditorWrap = null!;
    private ComboBox _valueEditorMaxLines = null!;
    private TextBox _nullDisplay = null!;
    private ComboBox _binaryDisplay = null!;

    /// <summary>DataGrip 数据编辑器与查看器设置页官方文档地址；「日期模式」链接指向它，不用占位。</summary>
    private const string DataEditorDocUrl = "https://www.jetbrains.com/help/datagrip/2026.3/settings-tools-database-data-views.html";

    private Control BuildGridExportPage() => Page(
        BuildGridCard(),
        BuildValueEditorCard(),
        BuildExportCard(),
        BuildDataSortingCard(),
        BuildDataModificationCard(),
        BuildUrlClickCard(),
        BuildCustomFormatsCard());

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

        _gridFontSize = Choice(new[] { "11", "12", "13", "14" }, Math.Clamp((int)Math.Round(_draft.GridFontSize) - 11, 0, 3));
        _gridFontSize.SelectionChanged += (_, _) =>
        {
            _draft.GridFontSize = 11 + Math.Clamp(_gridFontSize.SelectedIndex, 0, 3);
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
            RegisterRow(GridExportPageKey, Ui.T("Grid Font Size"), _gridFontSize, "gridFontSize",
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
        _valueEditorWrap = Check(Ui.T("Value Editor Wrap"), _draft.ValueEditorWrap);
        _valueEditorWrap.IsCheckedChanged += (_, _) =>
        {
            _draft.ValueEditorWrap = _valueEditorWrap.IsChecked == true;
            MarkDirty();
        };
        var valueEditorWrapRow = RegisterCheck(GridExportPageKey, _valueEditorWrap, new[] { "value editor", "wrap" });

        _valueEditorMaxLines = Choice(new[] { "5", "10", "20", "50", "100" }, MaxLinesIndex(_draft.ValueEditorMaxLines));
        _valueEditorMaxLines.SelectionChanged += (_, _) =>
        {
            _draft.ValueEditorMaxLines = MaxLinesValue(_valueEditorMaxLines.SelectedIndex);
            MarkDirty();
        };

        _nullDisplay = TextBoxInput(_draft.NullDisplay);
        _nullDisplay.TextChanged += (_, _) =>
        {
            SyncNullDisplayForTest();
            MarkDirty();
        };

        _binaryDisplay = Choice(new[] { Ui.T("Hexadecimal"), "Base64", Ui.T("Decimal") }, BinaryIndex(_draft.BinaryDisplay));
        _binaryDisplay.SelectionChanged += (_, _) =>
        {
            _draft.BinaryDisplay = _binaryDisplay.SelectedIndex switch
            {
                1 => "base64",
                2 => "decimal",
                _ => "hex",
            };
            MarkDirty();
        };

        return Card(Ui.T("Value Editor Card"),
            valueEditorWrapRow,
            RegisterRow(GridExportPageKey, Ui.T("Max Lines"), _valueEditorMaxLines, null,
                new[] { "value editor", "max lines" }),
            RegisterRow(GridExportPageKey, Ui.T("Null Display"), _nullDisplay, null,
                new[] { "null", "null display" }),
            RegisterRow(GridExportPageKey, Ui.T("Binary Display"), _binaryDisplay, null,
                new[] { "binary", "blob" }));
    }

    /// <summary>
    /// 自检接缝：把 NULL 显示文本框当前值按同一口径同步进草稿。未挂载到可视树时
    /// 文本框 TextChanged 不触发，无头回归经此接缝走与事件处理器相同的写入口径；产品代码不得调用。
    /// </summary>
    internal void SyncNullDisplayForTest()
    {
        var raw = _nullDisplay.Text?.Trim() ?? string.Empty;
        _draft.NullDisplay = string.IsNullOrEmpty(raw) ? "NULL" : raw;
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

    private Control BuildDataSortingCard()
    {
        var sortViaOrderBy = Check(Ui.T("Sort Via Order By"), _draft.SortViaOrderBy);
        sortViaOrderBy.IsCheckedChanged += (_, _) =>
        {
            _draft.SortViaOrderBy = sortViaOrderBy.IsChecked == true;
            MarkDirty();
        };
        var sortViaOrderByRow = RegisterCheck(GridExportPageKey, sortViaOrderBy, new[] { "order by", "sort", "server" });

        var primaryKeySort = Choice(
            new[] { Ui.T("Grid Sort Ascending"), Ui.T("Grid Sort Descending") },
            PrimaryKeySortIndex(_draft.NumericPrimaryKeySort));
        primaryKeySort.SelectionChanged += (_, _) =>
        {
            _draft.NumericPrimaryKeySort = PrimaryKeySortValue(primaryKeySort.SelectedIndex);
            MarkDirty();
        };

        var appendModifier = Choice(
            new[] { Ui.T("Modifier Alt Click"), Ui.T("Modifier Ctrl Click"), Ui.T("Modifier Shift Click") },
            AppendModifierIndex(_draft.SortAppendModifier));
        appendModifier.SelectionChanged += (_, _) =>
        {
            _draft.SortAppendModifier = AppendModifierValue(appendModifier.SelectedIndex);
            MarkDirty();
        };

        return Card(Ui.T("Data Sorting Card"),
            sortViaOrderByRow,
            RegisterRow(GridExportPageKey, Ui.T("Sort By Numeric Primary Key"), primaryKeySort, null,
                new[] { "primary key", "sort", "ascending", "descending" }),
            RegisterRow(GridExportPageKey, Ui.T("Add Columns To Sorting"), appendModifier, null,
                new[] { "append", "stacked", "sort", "modifier" }));
    }

    private Control BuildDataModificationCard()
    {
        var submitImmediately = Check(Ui.T("Submit Changes Immediately"), _draft.SubmitChangesImmediately);
        submitImmediately.IsCheckedChanged += (_, _) =>
        {
            _draft.SubmitChangesImmediately = submitImmediately.IsChecked == true;
            MarkDirty();
        };
        var submitImmediatelyRow = RegisterCheck(
            GridExportPageKey, submitImmediately, new[] { "submit", "commit", "immediate", "edit" });

        var allowEditJoin = Check(Ui.T("Allow Edit Join Queries"), _draft.AllowEditJoinQueries);
        allowEditJoin.IsCheckedChanged += (_, _) =>
        {
            _draft.AllowEditJoinQueries = allowEditJoin.IsChecked == true;
            MarkDirty();
        };
        var allowEditJoinRow = RegisterCheck(
            GridExportPageKey, allowEditJoin, new[] { "join", "edit", "query" });

        var previewBeforeJoinCommit = Check(Ui.T("Show Dml Preview Before Join Commit"), _draft.ShowDmlPreviewBeforeJoinCommit);
        previewBeforeJoinCommit.IsCheckedChanged += (_, _) =>
        {
            _draft.ShowDmlPreviewBeforeJoinCommit = previewBeforeJoinCommit.IsChecked == true;
            MarkDirty();
        };
        var previewRow = RegisterCheck(
            GridExportPageKey, previewBeforeJoinCommit, new[] { "join", "dml", "preview", "commit" });

        return Card(Ui.T("Data Modification Card"), submitImmediatelyRow, allowEditJoinRow, previewRow);
    }

    private Control BuildUrlClickCard()
    {
        var secureLinks = Check(Ui.T("Open Secure Links"), _draft.OpenSecureLinks);
        secureLinks.IsCheckedChanged += (_, _) =>
        {
            _draft.OpenSecureLinks = secureLinks.IsChecked == true;
            MarkDirty();
        };
        var secureLinksRow = RegisterCheck(
            GridExportPageKey, secureLinks, new[] { "https", "secure", "url", "link" });

        var httpLinks = Check(Ui.T("Open Http Links"), _draft.OpenHttpLinks);
        httpLinks.IsCheckedChanged += (_, _) =>
        {
            _draft.OpenHttpLinks = httpLinks.IsChecked == true;
            MarkDirty();
        };
        var httpLinksRow = RegisterCheck(
            GridExportPageKey, httpLinks, new[] { "http", "url", "link" });

        var localFileLinks = Check(Ui.T("Open Local File Links"), _draft.OpenLocalFileLinks);
        localFileLinks.IsCheckedChanged += (_, _) =>
        {
            _draft.OpenLocalFileLinks = localFileLinks.IsChecked == true;
            MarkDirty();
        };
        var localFileLinksRow = RegisterCheck(
            GridExportPageKey, localFileLinks, new[] { "local", "file", "path", "link" });

        var assumeHttp = Check(Ui.T("Assume Http When Protocol Missing"), _draft.AssumeHttpWhenProtocolMissing);
        assumeHttp.IsCheckedChanged += (_, _) =>
        {
            _draft.AssumeHttpWhenProtocolMissing = assumeHttp.IsChecked == true;
            MarkDirty();
        };
        var assumeHttpRow = RegisterCheck(
            GridExportPageKey, assumeHttp, new[] { "protocol", "missing", "assume", "http", "url" });

        return Card(Ui.T("Url Click Card"), secureLinksRow, httpLinksRow, localFileLinksRow, assumeHttpRow);
    }

    private Control BuildCustomFormatsCard()
    {
        var dateTime = PatternInput(_draft.DateTimeFormat, TemporalFormats.Default.DateTime,
            value => _draft.DateTimeFormat = value);
        var dateTimeWithZone = PatternInput(_draft.DateTimeWithZoneFormat, TemporalFormats.Default.DateTimeWithZone,
            value => _draft.DateTimeWithZoneFormat = value);
        var time = PatternInput(_draft.TimeFormat, TemporalFormats.Default.Time,
            value => _draft.TimeFormat = value);
        var timeWithZone = PatternInput(_draft.TimeWithZoneFormat, TemporalFormats.Default.TimeWithZone,
            value => _draft.TimeWithZoneFormat = value);
        var date = PatternInput(_draft.DateFormat, TemporalFormats.Default.Date,
            value => _draft.DateFormat = value);
        var timeZone = PatternInput(_draft.TimeZoneFormat, TemporalFormats.Default.TimeZone,
            value => _draft.TimeZoneFormat = value);

        return Card(Ui.T("Custom Date Formats Card"),
            RegisterRow(GridExportPageKey, Ui.T("Date Time Format"), dateTime, null,
                new[] { "date", "time", "timestamp", "format" }),
            RegisterRow(GridExportPageKey, Ui.T("Date Time With Zone Format"), dateTimeWithZone, null,
                new[] { "timestamp", "time zone", "format" }),
            RegisterRow(GridExportPageKey, Ui.T("Time Format"), time, null,
                new[] { "time", "format" }),
            RegisterRow(GridExportPageKey, Ui.T("Time With Zone Format"), timeWithZone, null,
                new[] { "time", "time zone", "format" }),
            RegisterRow(GridExportPageKey, Ui.T("Date Format"), date, null,
                new[] { "date", "format" }),
            RegisterRow(GridExportPageKey, Ui.T("Time Zone Format"), timeZone, null,
                new[] { "time zone", "offset", "format" }),
            RegisterRow(GridExportPageKey, Ui.T("Date Pattern Link"), DatePatternLink(), null,
                new[] { "date", "pattern", "docs" }));
    }

    private TextBox PatternInput(string value, string fallback, Action<string> apply)
    {
        var box = TextBoxInput(value);
        box.TextChanged += (_, _) =>
        {
            var raw = box.Text?.Trim() ?? string.Empty;
            apply(string.IsNullOrEmpty(raw) ? fallback : raw);
            MarkDirty();
        };
        return box;
    }

    /// <summary>「日期模式」链接：打开官方设置页原文，不挂 # 占位。</summary>
    private static Button DatePatternLink()
    {
        var button = new Button
        {
            Content = Ui.T("Date Pattern Link"),
            MinWidth = 104,
            Height = 32,
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        button.Click += (_, _) =>
        {
            try
            {
                Process.Start(new ProcessStartInfo { FileName = DataEditorDocUrl, UseShellExecute = true });
            }
            catch (Exception ex)
            {
                Console.WriteLine("OPEN_DOC=" + ex.Message);
            }
        };
        return button;
    }

    private static int PrimaryKeySortIndex(string sort) =>
        string.Equals(sort, "desc", StringComparison.OrdinalIgnoreCase) ? 1 : 0;

    private static string PrimaryKeySortValue(int index) => index == 1 ? "desc" : "asc";

    private static int AppendModifierIndex(string modifier) => modifier.ToLowerInvariant() switch
    {
        "ctrl" => 1,
        "shift" => 2,
        _ => 0,
    };

    private static string AppendModifierValue(int index) => index switch
    {
        1 => "ctrl",
        2 => "shift",
        _ => "alt",
    };
}
