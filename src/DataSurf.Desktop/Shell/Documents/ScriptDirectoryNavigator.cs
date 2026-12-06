using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using DataSurf.Core.Actions;

namespace DataSurf.Desktop.Shell.Documents;

/// <summary>脚本目录分组：聚合器、提取器、通用。</summary>
public enum ScriptScriptKind
{
    Aggregator,
    Extractor,
    General,
}

/// <summary>一个脚本目录分组：标题、说明与落入该组的自定义动作。</summary>
internal sealed record ScriptDirectoryGroup(
    ScriptScriptKind Kind,
    string Title,
    string Description,
    IReadOnlyList<CustomAction> Actions);

/// <summary>
/// 脚本目录定位服务：把 <see cref="CustomActionStore"/> 里的真实动作按用途分组，
/// 聚合器 / 提取器 / 通用各成一目录；执行统一交回外壳既有控制台管道，不在此空跑。
/// </summary>
internal static class ScriptDirectoryNavigator
{
    public static IReadOnlyList<ScriptDirectoryGroup> Group(IReadOnlyList<CustomAction> actions)
    {
        var aggregators = new List<CustomAction>();
        var extractors = new List<CustomAction>();
        var general = new List<CustomAction>();

        foreach (var action in actions)
        {
            var text = (action.Name + " " + action.Description + " " + action.Sql).ToLowerInvariant();
            if (IsAggregator(text))
            {
                aggregators.Add(action);
            }
            else if (IsExtractor(text))
            {
                extractors.Add(action);
            }
            else
            {
                general.Add(action);
            }
        }

        return
        [
            new ScriptDirectoryGroup(ScriptScriptKind.Aggregator, "聚合器脚本", "按维度汇总、分组统计类动作", aggregators),
            new ScriptDirectoryGroup(ScriptScriptKind.Extractor, "提取器脚本", "拆列、抽取、逆透视类动作", extractors),
            new ScriptDirectoryGroup(ScriptScriptKind.General, "通用脚本", "其余连接级 / 表节点动作", general),
        ];
    }

    private static bool IsAggregator(string text) =>
        text.Contains("aggregator", StringComparison.Ordinal)
        || text.Contains("聚合", StringComparison.Ordinal)
        || text.Contains("汇总", StringComparison.Ordinal)
        || text.Contains("group by", StringComparison.Ordinal)
        || text.Contains("count(", StringComparison.Ordinal)
        || text.Contains("sum(", StringComparison.Ordinal)
        || text.Contains("avg(", StringComparison.Ordinal);

    private static bool IsExtractor(string text) =>
        text.Contains("extractor", StringComparison.Ordinal)
        || text.Contains("提取", StringComparison.Ordinal)
        || text.Contains("抽取", StringComparison.Ordinal)
        || text.Contains("逆透视", StringComparison.Ordinal)
        || text.Contains("unpivot", StringComparison.Ordinal)
        || text.Contains("拆分", StringComparison.Ordinal);
}

/// <summary>脚本目录导航窗：三组动作平铺，运行按钮交回外壳执行管道。</summary>
internal sealed class ScriptDirectoryWindow : Window
{
    private readonly List<ScriptDirectoryGroup> _groups;

    /// <summary>运行某个动作；由外壳走既有控制台管道执行。</summary>
    public Func<CustomAction, Task>? RunAction { get; set; }

    public ScriptDirectoryWindow(IReadOnlyList<CustomAction> actions)
    {
        _groups = ScriptDirectoryNavigator.Group(actions).ToList();

        Title = "脚本目录";
        Width = 720;
        Height = 600;
        MinHeight = 440;
        CanResize = true;
        Background = Palette.Surface;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var root = new StackPanel { Margin = new Thickness(16), Spacing = 14 };
        foreach (var group in _groups)
        {
            root.Children.Add(BuildGroup(group));
        }

        Content = new ScrollViewer { Content = root, Padding = new Thickness(0, 0, 0, 8) };
    }

    /// <summary>自检回读：分组数。</summary>
    public int GroupCountForTest => _groups.Count;

    /// <summary>自检回读：动作总数。</summary>
    public int ActionCountForTest => _groups.Sum(static group => group.Actions.Count);

    /// <summary>自检回读：各组标题与条数。</summary>
    public string SummaryForTest => string.Join(
        " | ",
        _groups.Select(static group => group.Title + "=" + group.Actions.Count));

    private Control BuildGroup(ScriptDirectoryGroup group)
    {
        var title = new TextBlock
        {
            Text = group.Title,
            FontSize = 13,
            FontWeight = FontWeight.SemiBold,
            Foreground = Palette.TextStrong,
        };
        var description = new TextBlock
        {
            Text = group.Description,
            FontSize = 11,
            Foreground = Palette.Faint,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 2, 0, 6),
        };

        var panel = new StackPanel { Spacing = 4 };
        if (group.Actions.Count == 0)
        {
            panel.Children.Add(new TextBlock
            {
                Text = "（该目录暂无动作）",
                FontSize = 11,
                Foreground = Palette.Faint,
                Margin = new Thickness(4, 0, 0, 0),
            });
        }
        else
        {
            foreach (var action in group.Actions)
            {
                panel.Children.Add(BuildActionRow(action));
            }
        }

        return new StackPanel { Spacing = 2, Children = { title, description, panel } };
    }

    private Control BuildActionRow(CustomAction action)
    {
        var scope = action.Scope == "node"
            ? "表节点 · " + (action.Schema ?? string.Empty) + "." + (action.Table ?? string.Empty)
            : "连接级";
        var name = new TextBlock
        {
            Text = action.Name,
            FontSize = 12,
            FontWeight = FontWeight.SemiBold,
            Foreground = Palette.Text,
        };
        var meta = new TextBlock
        {
            Text = scope,
            FontSize = 11,
            Foreground = Palette.Faint,
        };
        var textStack = new StackPanel { Spacing = 1, Children = { name, meta } };
        var run = new Button { Content = "运行", MinWidth = 72, Margin = new Thickness(8, 0, 0, 0) };
        run.Click += async (_, _) =>
        {
            if (RunAction is { } runAction)
            {
                await runAction(action);
            }
        };

        var row = new DockPanel { Children = { textStack, run } };
        DockPanel.SetDock(run, Dock.Right);
        return row;
    }
}
