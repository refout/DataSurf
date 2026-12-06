using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Core.History;

namespace DataSurf.Desktop.Schema.Sync;
/// <summary>一行的归属：两侧都有、只在左、只在右。</summary>
internal enum PlanSide
{
    Both,
    Left,
    Right,
}

internal sealed record PlanLine(PlanSide Side, string LeftLine, string Left, string RightLine, string Right);

/// <summary>
/// 两份执行计划并排对齐：按行 diff，左删右增各自单列，行号保持原样。
/// </summary>
internal sealed class PlanCompareWindow : Window
{
    private readonly IReadOnlyList<PlanLine> _lines;

    public PlanCompareWindow(string leftLabel, string leftPlan, string rightLabel, string rightPlan)
    {
        _lines = Build(leftPlan, rightPlan);

        Title = "执行计划对比";
        Width = 980;
        Height = 600;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = Palette.Background;

        var heading = new TextBlock
        {
            Text = "左：" + leftLabel + "　右：" + rightLabel,
            FontSize = 13,
            Foreground = Palette.TextStrong,
        };

        var summary = new TextBlock
        {
            Text = Count(PlanSide.Both) + " 行相同 · 左侧独有 " + Count(PlanSide.Left)
                   + " 行 · 右侧独有 " + Count(PlanSide.Right) + " 行",
            FontSize = 11,
            Foreground = Palette.Muted,
            Margin = new Thickness(0, 4, 0, 8),
        };

        var grid = new DataGrid
        {
            AutoGenerateColumns = false,
            IsReadOnly = true,
            HeadersVisibility = DataGridHeadersVisibility.Column,
            ItemsSource = _lines,
            GridLinesVisibility = DataGridGridLinesVisibility.Horizontal,
        };
        grid.Columns.Add(Column("左行", static line => line.LeftLine, 64));
        grid.Columns.Add(Column("左侧计划", static line => line.Left, 1));
        grid.Columns.Add(Column("右行", static line => line.RightLine, 64));
        grid.Columns.Add(Column("右侧计划", static line => line.Right, 1));

        var close = new Button { Content = "关闭", MinWidth = 80, HorizontalAlignment = HorizontalAlignment.Right };
        close.Click += (_, _) => Close();

        var body = new DockPanel { Margin = new Thickness(14, 12, 14, 12) };
        DockPanel.SetDock(close, Dock.Bottom);
        body.Children.Add(close);
        DockPanel.SetDock(summary, Dock.Top);
        body.Children.Add(summary);
        DockPanel.SetDock(heading, Dock.Top);
        body.Children.Add(heading);
        body.Children.Add(grid);

        Content = body;
    }

    /// <summary>不对称的行用「−/+」标记，两侧并列显示。</summary>
    public static IReadOnlyList<PlanLine> Build(string leftPlan, string rightPlan)
    {
        var result = new List<PlanLine>();
        foreach (var row in LineDiff.Compare(leftPlan ?? string.Empty, rightPlan ?? string.Empty))
        {
            switch (row.Kind)
            {
                case DiffKind.Same:
                    result.Add(new PlanLine(PlanSide.Both, row.OldLine?.ToString() ?? string.Empty, row.Text,
                        row.NewLine?.ToString() ?? string.Empty, row.Text));
                    break;
                case DiffKind.Removed:
                    result.Add(new PlanLine(PlanSide.Left, row.OldLine?.ToString() ?? string.Empty, "− " + row.Text,
                        string.Empty, string.Empty));
                    break;
                case DiffKind.Added:
                    result.Add(new PlanLine(PlanSide.Right, string.Empty, string.Empty,
                        row.NewLine?.ToString() ?? string.Empty, "+ " + row.Text));
                    break;
            }
        }

        return result;
    }

    private int Count(PlanSide side) => _lines.Count(line => line.Side == side);

    /// <summary>列内容直接取值，不用反射 Binding，保证 NativeAOT 下也能跑。</summary>
    private static DataGridTemplateColumn Column(string header, Func<PlanLine, string> read, double width) => new()
    {
        Header = header,
        Width = width == 1
            ? new DataGridLength(1, DataGridLengthUnitType.Star)
            : new DataGridLength(width),
        CellTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<PlanLine>(
            (line, _) => new TextBlock
            {
                Text = line is null ? string.Empty : read(line),
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
            },
            true),
    };
}

