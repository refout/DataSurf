using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Core.Results;

namespace DataSurf.Desktop.Grid.Export;
/// <summary>比较当前单元格与另一段文本；只做逐字符统计，不写回结果。</summary>
internal sealed class CellCompareWindow : Window
{
    private readonly TextBox _left;
    private readonly TextBox _right;
    private readonly TextBlock _summary = new();

    public CellCompareWindow(string column, string left, string right)
    {
        Title = "比较单元格 · " + column;
        Width = 980;
        Height = 560;
        Background = Palette.Background;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        _left = Editor(left);
        _right = Editor(right);

        var grid = new Avalonia.Controls.Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,*"),
            RowDefinitions = new RowDefinitions("Auto,*"),
            Margin = new Thickness(12, 8, 12, 8),
        };
        var leftLabel = Label("当前单元格");
        var rightLabel = Label("对比值（剪贴板）");
        Avalonia.Controls.Grid.SetColumn(rightLabel, 1);
        grid.Children.Add(leftLabel);
        grid.Children.Add(rightLabel);
        Avalonia.Controls.Grid.SetRow(_left, 1);
        Avalonia.Controls.Grid.SetRow(_right, 1);
        Avalonia.Controls.Grid.SetColumn(_right, 1);
        grid.Children.Add(_left);
        grid.Children.Add(_right);

        _summary.FontSize = 11;
        _summary.Foreground = Palette.Muted;
        _summary.Margin = new Thickness(12, 4, 12, 0);

        var compare = new Button { Content = "比较", MinWidth = 88, IsDefault = true };
        compare.Click += (_, _) => Compare();
        var close = new Button { Content = "关闭", MinWidth = 80, IsCancel = true };
        close.Click += (_, _) => Close();
        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(12, 0, 12, 12),
            Children = { compare, close },
        };

        var root = new DockPanel();
        DockPanel.SetDock(_summary, Dock.Top);
        DockPanel.SetDock(actions, Dock.Bottom);
        root.Children.Add(_summary);
        root.Children.Add(actions);
        root.Children.Add(grid);
        Content = root;

        Compare();
    }

    public static void ShowFor(string column, string left, string right, Window owner) =>
        new CellCompareWindow(column, left, right).Show(owner);

    internal static CellCompareWindow ForTest(string column, string left, string right) =>
        new CellCompareWindow(column, left, right);

    internal string SummaryForTest => _summary.Text ?? string.Empty;

    internal void SetTextForTest(string left, string right)
    {
        _left.Text = left;
        _right.Text = right;
        Compare();
    }

    private void Compare()
    {
        var left = _left.Text ?? string.Empty;
        var right = _right.Text ?? string.Empty;
        var diff = TextDifference.Compare(left, right);
        if (diff.Same)
        {
            _summary.Text = "相同 · " + left.Length + " 字符 · " + diff.LeftLines + " 行";
            return;
        }

        _summary.Text = "不同 · 首个差异在第 " + (diff.FirstDifference + 1) + " 个字符 · 差 "
                        + diff.DifferentCharacters + " 个字符 · 左 " + diff.LeftLines
                        + " 行 / 右 " + diff.RightLines + " 行";
        var offset = Math.Clamp(diff.FirstDifference, 0, left.Length);
        _left.SelectionStart = offset;
        _left.SelectionEnd = offset;
    }

    private static TextBox Editor(string text) => new()
    {
        Text = text,
        AcceptsReturn = true,
        AcceptsTab = true,
        TextWrapping = TextWrapping.NoWrap,
        FontFamily = new Avalonia.Media.FontFamily(Palette.MonoFont),
        FontSize = 12,
        Background = Palette.Surface,
        Foreground = Palette.Text,
        Margin = new Thickness(0, 2, 8, 0),
    };

    private static TextBlock Label(string text) => new()
    {
        Text = text,
        FontSize = 11,
        Foreground = Palette.Muted,
        Margin = new Thickness(0, 0, 8, 4),
    };
}
