using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Core.Settings;

namespace DataSurf.Desktop.Schema.Tree;

/// <summary>
/// 结构树节点上的标记色渲染：在标签前挂一枚小圆点；颜色取自 <see cref="UiSettings.ObjectColorTags"/>，
/// 未单独着色的对象按设置继承 schema 色。只在新分部文件里做遍历与装饰，不改受保护的节点构建逻辑。
/// </summary>
internal sealed partial class SchemaTree
{
    private const string ColorDotTag = "ds-color-dot";

    /// <summary>按设置重绘全部已加载节点的标记色；新增节点挂出后由外壳再调一次。</summary>
    internal void RepaintColorTags(UiSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        foreach (var root in _roots)
        {
            PaintSubtree(root, settings);
        }
    }

    private void PaintSubtree(SchemaNode node, UiSettings settings)
    {
        ApplyNodeColor(node, settings);
        foreach (var child in node.Children)
        {
            PaintSubtree(child, settings);
        }
    }

    private void ApplyNodeColor(SchemaNode node, UiSettings settings)
    {
        string? hex;
        if (node.ObjectRef is { } reference)
        {
            hex = ObjectTagKeys.ResolveColor(
                    settings.ObjectColorTags, reference.Container, reference.Name, settings.ColorPropagateToSchema)
                ?? ResolveRuleColor(settings.ColorRules, reference.Kind, reference.Name);
        }
        else if (node.SchemaRef is { } schema)
        {
            hex = settings.ObjectColorTags.TryGetValue(
                ObjectTagKeys.ColorSchema(schema.Name), out var inherited) ? inherited : null;
        }
        else
        {
            hex = null;
        }

        if (string.IsNullOrWhiteSpace(hex))
        {
            if (node.ColorDot is { } existing)
            {
                existing.IsVisible = false;
            }

            return;
        }

        var brush = ParseColorBrush(hex);
        if (node.ColorDot is null)
        {
            node.ColorDot = new Border
            {
                Tag = ColorDotTag,
                Width = 8,
                Height = 8,
                CornerRadius = new CornerRadius(4),
                Background = brush,
                Margin = new Thickness(0, 0, 2, 0),
                VerticalAlignment = VerticalAlignment.Center,
            };
        }
        else
        {
            node.ColorDot.Background = brush;
            node.ColorDot.IsVisible = true;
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
