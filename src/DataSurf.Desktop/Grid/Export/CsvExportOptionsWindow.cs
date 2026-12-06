using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;

namespace DataSurf.Desktop.Grid.Export;

/// <summary>
/// CSV 导出前的小设置面板：分隔符、引号、表头、编码、换行符与 NULL 占位。
/// 确认后写回既有 <see cref="UiSettings"/>，复制与导出 CSV 都按这套口径生成。
/// </summary>
internal sealed class CsvExportOptionsWindow : Window
{
    private static readonly (string Label, string Value)[] Delimiters =
    [
        ("逗号  ,", ","),
        ("分号  ;", ";"),
        ("制表符  \\t", "\t"),
        ("竖线  |", "|"),
    ];

    private static readonly (string Label, string Value)[] Quotes =
    [
        ("双引号  \\\"", "\""),
        ("单引号  '", "'"),
        ("不加引号", string.Empty),
    ];

    private static readonly (string Label, string Value)[] Encodings =
    [
        ("UTF-8", "utf-8"),
        ("UTF-8 带 BOM", "utf-8-bom"),
        ("UTF-16 LE", "utf-16"),
    ];

    private static readonly (string Label, string Value)[] LineEndings =
    [
        ("CRLF（\\r\\n）", "crlf"),
        ("LF（\\n）", "lf"),
    ];

    private readonly ComboBox _delimiter;
    private readonly ComboBox _quote;
    private readonly CheckBox _header;
    private readonly ComboBox _encoding;
    private readonly ComboBox _lineEnding;
    private readonly TextBox _nullText;

    private CsvExportOptionsWindow(CsvExportOptions current)
    {
        Title = "CSV 导出设置";
        Width = 420;
        Height = 380;
        Background = Palette.Background;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        _delimiter = Combo(Delimiters, current.Delimiter);
        _quote = Combo(Quotes, current.QuoteChar);
        _encoding = Combo(Encodings, current.Encoding);
        _lineEnding = Combo(LineEndings, current.LineEnding);
        _header = new CheckBox { Content = "首行作为表头", IsChecked = current.IncludeHeader, Margin = new Thickness(0, 6, 0, 6) };
        _nullText = new TextBox { Text = current.NullText, Margin = new Thickness(0, 2, 0, 0) };

        var rows = new StackPanel { Spacing = 8, Margin = new Thickness(16, 16, 16, 8) };
        rows.Children.Add(Row("分隔符", _delimiter));
        rows.Children.Add(Row("引号字符", _quote));
        rows.Children.Add(_header);
        rows.Children.Add(Row("编码", _encoding));
        rows.Children.Add(Row("换行符", _lineEnding));
        rows.Children.Add(Row("NULL 占位", _nullText));

        var save = new Button { Content = "确定", MinWidth = 88, IsDefault = true };
        save.Click += (_, _) => Confirm();
        var cancel = new Button { Content = "取消", MinWidth = 80, IsCancel = true };
        cancel.Click += (_, _) => Close();
        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(16, 0, 16, 16),
            Children = { save, cancel },
        };

        var root = new DockPanel();
        DockPanel.SetDock(actions, Dock.Bottom);
        root.Children.Add(actions);
        root.Children.Add(rows);
        Content = root;
    }

    public static void ShowFor(Window owner, CsvExportOptions current) =>
        new CsvExportOptionsWindow(current).Show(owner);

    internal static CsvExportOptionsWindow ForTest(CsvExportOptions current) => new(current);

    internal CsvExportOptions OptionsForTest => BuildOptions();

    private static ComboBox Combo((string Label, string Value)[] entries, string selected)
    {
        var combo = new ComboBox
        {
            ItemsSource = entries.Select(static entry => entry.Label).ToArray(),
            Margin = new Thickness(0, 2, 0, 0),
        };
        var index = Array.FindIndex(entries, entry => entry.Value.Equals(selected, StringComparison.Ordinal));
        combo.SelectedIndex = index < 0 ? 0 : index;
        return combo;
    }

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

    private static string ValueOf(ComboBox combo, (string Label, string Value)[] entries) =>
        combo.SelectedIndex >= 0 && combo.SelectedIndex < entries.Length
            ? entries[combo.SelectedIndex].Value
            : entries[0].Value;

    private CsvExportOptions BuildOptions() => new(
        ValueOf(_delimiter, Delimiters),
        ValueOf(_quote, Quotes),
        _header.IsChecked == true,
        ValueOf(_encoding, Encodings),
        ValueOf(_lineEnding, LineEndings),
        _nullText.Text ?? string.Empty);

    private void Confirm()
    {
        ResultGridView.SaveCsvOptions(BuildOptions());
        Close();
    }
}
