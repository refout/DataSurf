using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Core.Schema;
using DataSurf.Core.Settings;

namespace DataSurf.Desktop.Schema.Tree;

/// <summary>
/// 结构树节点上的标记色渲染：复用节点头部 StackPanel，在标签前插一枚小圆点；
/// 颜色取自 <see cref="UiSettings.ObjectColorTags"/>，未单独着色的对象按设置继承 schema 色。
/// 只在新分部文件里做遍历与装饰，不改受保护的树节点构建逻辑。
/// </summary>
internal sealed partial class SchemaTree
{
    private const string ColorDotTag = "ds-color-dot";

    /// <summary>按设置重绘全部已加载节点的标记色；新增节点挂出后由外壳再调一次。</summary>
    internal void RepaintColorTags(UiSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        foreach (var item in _view.Items)
        {
            if (item is TreeViewItem node)
            {
                PaintSubtree(node, settings);
            }
        }
    }

    private void PaintSubtree(TreeViewItem node, UiSettings settings)
    {
        ApplyNodeColor(node, settings);
        foreach (var child in node.Items)
        {
            if (child is TreeViewItem nested)
            {
                PaintSubtree(nested, settings);
            }
        }
    }

    private void ApplyNodeColor(TreeViewItem node, UiSettings settings)
    {
        string? hex = node.Tag switch
        {
            ObjectRef reference => ObjectTagKeys.ResolveColor(
                settings.ObjectColorTags, reference.Container, reference.Name, settings.ColorPropagateToSchema)
                ?? ResolveRuleColor(settings.ColorRules, reference.Kind, reference.Name),
            SchemaRef schema => settings.ObjectColorTags.TryGetValue(
                ObjectTagKeys.ColorSchema(schema.Name), out var inherited) ? inherited : null,
            _ => null,
        };

        if (node.Header is not StackPanel header)
        {
            return;
        }

        var existing = header.Children.OfType<Border>().FirstOrDefault(child => child.Tag as string == ColorDotTag);
        if (string.IsNullOrWhiteSpace(hex))
        {
            if (existing is not null)
            {
                header.Children.Remove(existing);
            }

            return;
        }

        var brush = ParseColorBrush(hex);
        if (existing is null)
        {
            var dot = new Border
            {
                Tag = ColorDotTag,
                Width = 8,
                Height = 8,
                CornerRadius = new CornerRadius(4),
                Background = brush,
                Margin = new Thickness(0, 0, 2, 0),
                VerticalAlignment = VerticalAlignment.Center,
            };
            header.Children.Insert(0, dot);
        }
        else
        {
            existing.Background = brush;
        }
    }

    private static string? ResolveRuleColor(IReadOnlyList<ColorRule> rules, string? kind, string? name)
    {
        foreach (var rule in rules)
        {
            if (rule.Matches(kind, name))
            {
                return rule.Color;
            }
        }

        return null;
    }

    private static IBrush ParseColorBrush(string hex) =>
        Color.TryParse(hex, out var color) ? new SolidColorBrush(color) : Palette.Faint;
}
