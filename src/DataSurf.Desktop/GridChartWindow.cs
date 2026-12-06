using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;

namespace DataSurf.Desktop;

/// <summary>结果图表：当前数值列按可见行画横向条形图，不聚合、不改结果。</summary>
internal sealed class GridChartWindow : Window
{
    private readonly ResultGridView _grid;
    private readonly ComboBox _columns = new();
    private readonly ComboBox _order = new();
    private readonly Canvas _canvas = new();
    private readonly TextBlock _summary = new();

    private GridChartWindow(ResultGridView grid)
    {
        _grid = grid;
        Title = "图表视图";
        Width = 820;
        Height = 620;
        Background = Palette.Background;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        Content = BuildLayout();
        FillColumns();
    }

    public static void ShowFor(ResultGridView grid, Window owner)
    {
        var window = new GridChartWindow(grid);
        grid.AttachChart(window);
        window.Closed += (_, _) => grid.OnChartClosed(window);
        window.Show(owner);
    }

    internal static GridChartWindow ForTest(ResultGridView grid) => new GridChartWindow(grid);

    internal string SummaryForTest => _summary.Text ?? string.Empty;

    internal int OrderForTest
    {
        get => _order.SelectedIndex;
        set => _order.SelectedIndex = value;
    }

    private Control BuildLayout()
    {
        _columns.MinWidth = 180;
        _columns.SelectionChanged += (_, _) => Draw();

        _order.ItemsSource = new[] { "行序", "值升序", "值降序" };
        _order.SelectedIndex = 0;
        _order.MinWidth = 100;
        _order.SelectionChanged += (_, _) => Draw();

        _summary.FontSize = 11;
        _summary.Foreground = Palette.Muted;
        _summary.VerticalAlignment = VerticalAlignment.Center;
        _summary.Margin = new Thickness(8, 0, 0, 0);

        var header = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Margin = new Thickness(12, 12, 12, 8),
            Children =
            {
                new TextBlock
                {
                    Text = "数值列",
                    FontSize = 12,
                    Foreground = Palette.Muted,
                    VerticalAlignment = VerticalAlignment.Center,
                },
                _columns,
                _order,
                _summary,
            },
        };

        _canvas.Background = Palette.Surface;
        _canvas.VerticalAlignment = VerticalAlignment.Top;
        _canvas.HorizontalAlignment = HorizontalAlignment.Left;
        var root = new DockPanel();
        DockPanel.SetDock(header, Dock.Top);
        root.Children.Add(header);
        root.Children.Add(new ScrollViewer
        {
            Content = _canvas,
            Margin = new Thickness(12, 0, 12, 12),
            VerticalContentAlignment = VerticalAlignment.Top,
            HorizontalContentAlignment = HorizontalAlignment.Left,
        });
        return root;
    }

    private void FillColumns()
    {
        var columns = _grid.NumericColumns();
        _columns.ItemsSource = columns.Select(static column => column.Name).ToArray();
        if (columns.Count > 0)
        {
            _columns.SelectedIndex = 0;
        }
        else
        {
            _summary.Text = "当前结果没有数值列";
        }
    }

    private void Draw()
    {
        _canvas.Children.Clear();
        var columns = _grid.NumericColumns();
        var selected = _columns.SelectedIndex;
        if (selected < 0 || selected >= columns.Count)
        {
            _canvas.Width = 760;
            _canvas.Height = 80;
            return;
        }

        var bars = _grid.ChartBars(columns[selected].Index);
        if (_order.SelectedIndex == 1)
        {
            bars = bars.OrderBy(static bar => bar.Value).ToArray();
        }
        else if (_order.SelectedIndex == 2)
        {
            bars = bars.OrderByDescending(static bar => bar.Value).ToArray();
        }
        var max = bars.Count == 0 ? 1 : Math.Max(1, bars.Max(static bar => Math.Abs(bar.Value)));
        const double labelWidth = 46;
        const double barMax = 560;
        var rowHeight = 26.0;
        _canvas.Width = 760;
        _canvas.Height = Math.Max(80, bars.Count * rowHeight + 16);
        _summary.Text = columns[selected].Name + " · " + bars.Count + " 行 · 最大 " + max.ToString("0.###");

        for (var i = 0; i < bars.Count; i++)
        {
            var (label, value) = bars[i];
            var top = i * rowHeight + 8;
            var row = new TextBlock
            {
                Text = label,
                FontSize = 11,
                Foreground = Palette.Faint,
                Width = labelWidth,
            };
            Canvas.SetLeft(row, 4);
            Canvas.SetTop(row, top + 3);
            _canvas.Children.Add(row);

            var width = Math.Max(2, barMax * Math.Abs(value) / max);
            var bar = new Rectangle
            {
                Width = width,
                Height = rowHeight - 8,
                Fill = value < 0 ? Palette.Error : Palette.Accent,
                RadiusX = 2,
                RadiusY = 2,
            };
            Canvas.SetLeft(bar, labelWidth + 6);
            Canvas.SetTop(bar, top);
            _canvas.Children.Add(bar);

            var text = new TextBlock
            {
                Text = value.ToString("0.###"),
                FontSize = 11,
                Foreground = Palette.Text,
            };
            Canvas.SetLeft(text, labelWidth + 10 + width);
            Canvas.SetTop(text, top + 3);
            _canvas.Children.Add(text);
        }
    }
}
