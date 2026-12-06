using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;

namespace DataSurf.Desktop.Grid.Export;

/// <summary>
/// 网格导入侧 CSV 选项面板：分隔符、引号、编码、表头行；与导出选项面板分离。
/// 确认后返回 <see cref="CsvImportOptions"/>，取消返回 null。
/// </summary>
internal sealed class CsvImportOptionsWindow : Window
{
    private record Choice(string Label, char Value);

    private static readonly Choice[] Delimiters =
    [
        new("逗号  ,", ','),
        new("制表符  \\t", '\t'),
        new("分号  ;", ';'),
        new("竖线  |", '|'),
    ];

    private static readonly Choice[] Quotes =
    [
        new("双引号  \"", '"'),
        new("单引号  '", '\''),
    ];

    private static readonly string[] Encodings = ["UTF-8", "GB18030", "ISO-8859-1"];

    private readonly ComboBox _delimiter;
    private readonly ComboBox _quote;
    private readonly ComboBox _encoding;
    private readonly ToggleButton _header;
    private readonly TextBox _nullText;

    private CsvImportOptionsWindow(CsvImportOptions current)
    {
        Title = "导入 CSV 选项";
        Width = 440;
        Height = 340;
        Background = Palette.Background;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        _delimiter = new ComboBox { ItemsSource = Delimiters.Select(static c => c.Label).ToArray(), SelectedIndex = 0 };
        _quote = new ComboBox { ItemsSource = Quotes.Select(static c => c.Label).ToArray(), SelectedIndex = 0 };
        _encoding = new ComboBox { ItemsSource = Encodings, SelectedIndex = 0 };
        _header = new ToggleButton { Content = "第一行为表头（按列名映射目标列）", IsChecked = current.IncludeHeader };
        _nullText = new TextBox { Text = current.NullText, PlaceholderText = "留空则空字段导入为 NULL" };

        SelectByValue(_delimiter, Delimiters, current.Delimiter);
        SelectByValue(_quote, Quotes, current.Quote);
        _encoding.SelectedItem = Encodings.Contains(current.EncodingName) ? current.EncodingName : Encodings[0];

        var rows = new StackPanel { Spacing = 10, Margin = new Thickness(16, 16, 16, 8) };
        rows.Children.Add(Row("分隔符", _delimiter));
        rows.Children.Add(Row("引号", _quote));
        rows.Children.Add(Row("编码", _encoding));
        rows.Children.Add(_header);
        rows.Children.Add(Row("NULL 文本", _nullText));

        var confirm = new Button { Content = "确定", MinWidth = 88, IsDefault = true };
        confirm.Click += (_, _) => Close(Build());
        var cancel = new Button { Content = "取消", MinWidth = 80, IsCancel = true };
        cancel.Click += (_, _) => Close(null);
        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(16, 0, 16, 16),
            Children = { cancel, confirm },
        };

        var root = new DockPanel();
        DockPanel.SetDock(actions, Dock.Bottom);
        root.Children.Add(actions);
        root.Children.Add(rows);
        Content = root;
    }

    public static Task<CsvImportOptions?> ShowAsync(Window owner, CsvImportOptions current) =>
        new CsvImportOptionsWindow(current).ShowDialog<CsvImportOptions?>(owner);

    internal static CsvImportOptionsWindow ForTest() => new(CsvImportOptions.Default);

    internal CsvImportOptions OptionsForTest => Build();

    private CsvImportOptions Build() => new(
        Delimiters[_delimiter.SelectedIndex < 0 ? 0 : _delimiter.SelectedIndex].Value,
        Quotes[_quote.SelectedIndex < 0 ? 0 : _quote.SelectedIndex].Value,
        (string)_encoding.SelectedItem!,
        _header.IsChecked == true,
        _nullText.Text ?? string.Empty);

    private static void SelectByValue(ComboBox box, Choice[] choices, char value)
    {
        var index = Array.FindIndex(choices, choice => choice.Value == value);
        box.SelectedIndex = index < 0 ? 0 : index;
    }

    private static DockPanel Row(string label, Control control)
    {
        var text = new TextBlock
        {
            Text = label,
            FontSize = 12,
            Foreground = Palette.Muted,
            VerticalAlignment = VerticalAlignment.Center,
            Width = 88,
        };
        var row = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(text, Dock.Left);
        row.Children.Add(text);
        row.Children.Add(control);
        return row;
    }
}
