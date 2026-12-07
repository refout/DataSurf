using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using DataSurf.Core.Results;

namespace DataSurf.Desktop.Grid.Export;
/// <summary>
/// 两个结果集的行级差异：只列出仅左有、仅右有和值不同的行，只能导出，没有执行入口。
/// </summary>
internal sealed class ResultCompareWindow : Window
{
    private readonly DiffResult _diff;
    private readonly string _leftLabel;
    private readonly string _rightLabel;
    private readonly TextBlock _summary = new();

    public ResultCompareWindow(DiffResult diff, string leftLabel, string rightLabel)
    {
        _diff = diff;
        _leftLabel = leftLabel;
        _rightLabel = rightLabel;

        Title = "结果集比较";
        Width = 900;
        Height = 560;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = Palette.Background;

        _summary.Text = diff.Rows.Count + " 处差异 · " + diff.Strategy
                        + (diff.Partial ? " · 仅比较已加载窗口" : string.Empty);
        _summary.FontSize = 11;
        _summary.Foreground = diff.Partial ? Palette.Error : Palette.Muted;

        var grid = new DataGrid
        {
            AutoGenerateColumns = false,
            IsReadOnly = true,
            HeadersVisibility = DataGridHeadersVisibility.Column,
            ItemsSource = diff.Rows.Select(ToView).ToArray(),
            GridLinesVisibility = DataGridGridLinesVisibility.Horizontal,
        };
        grid.Columns.Add(KindColumn(120));
        grid.Columns.Add(TextColumn("行", static view => view.Label, 140));
        grid.Columns.Add(TextColumn("左 → 右", static view => view.Detail, 1));

        var heading = new TextBlock
        {
            Text = "左：" + leftLabel + "　右：" + rightLabel,
            FontSize = 13,
            Foreground = Palette.TextStrong,
        };

        var export = new Button { Content = "导出 CSV…", MinWidth = 96 };
        export.Click += async (_, _) => await ExportAsync();

        var close = new Button { Content = "关闭", MinWidth = 80 };
        close.Click += (_, _) => Close();

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right,
            Children = { export, close },
        };

        var top = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        DockPanel.SetDock(actions, Dock.Right);
        top.Children.Add(actions);
        top.Children.Add(heading);

        var body = new DockPanel { Margin = new Thickness(14, 12, 14, 12) };
        DockPanel.SetDock(top, Dock.Top);
        body.Children.Add(top);
        DockPanel.SetDock(_summary, Dock.Top);
        body.Children.Add(_summary);
        body.Children.Add(grid);

        Content = body;
    }

    /// <summary>当前主题下三类标识的最低对比度比，自检回读。</summary>
    internal static double MinContrast => DiffColors.MinContrast();

    /// <summary>列内容直接取值，不用反射 Binding，保证 NativeAOT 下也能跑。</summary>
    private static DataGridTemplateColumn TextColumn(string header, Func<DiffView, string> read, double width) => new()
    {
        Header = header,
        Width = width == 1
            ? new DataGridLength(1, DataGridLengthUnitType.Star)
            : new DataGridLength(width),
        CellTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<DiffView>(
            (view, _) => new TextBlock
            {
                Text = view is null ? string.Empty : read(view),
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
            },
            true),
    };

    /// <summary>差异列：图标 + 颜色 + 文字三重标识，颜色随主题切换。</summary>
    private static DataGridTemplateColumn KindColumn(double width) => new()
    {
        Header = "差异",
        Width = new DataGridLength(width),
        CellTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<DiffView>(
            (view, _) =>
            {
                if (view is null)
                {
                    return new Panel();
                }

                var brush = DiffColors.Foreground(view.Kind);
                var panel = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 6,
                    VerticalAlignment = VerticalAlignment.Center,
                };
                panel.Children.Add(Icons.View(DiffColors.Icon(view.Kind), 13, brush));
                panel.Children.Add(new TextBlock
                {
                    Text = DiffColors.Label(view.Kind),
                    Foreground = brush,
                    FontSize = 12,
                    VerticalAlignment = VerticalAlignment.Center,
                });
                return panel;
            },
            true),
    };

    private static DiffView ToView(DiffRow row) => new(
        row.Kind,
        row.Label,
        row.Kind == DiffKind.Changed
            ? string.Join("；", row.Cells.Select(static cell =>
                cell.Column + "：" + Show(cell.Left) + " → " + Show(cell.Right)))
            : string.Empty);

    private static string Show(object? value) => value switch
    {
        null or DBNull => "NULL",
        byte[] bytes => "0x" + Convert.ToHexString(bytes),
        _ => value.ToString() ?? string.Empty,
    };

    private async Task ExportAsync()
    {
        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "导出比较结果",
            SuggestedFileName = "result-diff.csv",
            DefaultExtension = "csv",
            FileTypeChoices = new[]
            {
                new FilePickerFileType("CSV") { Patterns = new[] { "*.csv" } },
            },
        });

        if (file is null)
        {
            return;
        }

        var path = file.TryGetLocalPath() ?? Path.Combine(Path.GetTempPath(), file.Name);
        await File.WriteAllTextAsync(path, ResultSetDiff.ToCsv(_diff), new System.Text.UTF8Encoding(true));
        _summary.Text = "已导出：" + path + " · " + _diff.Rows.Count + " 处差异";
    }

    private sealed record DiffView(DiffKind Kind, string Label, string Detail);
}
