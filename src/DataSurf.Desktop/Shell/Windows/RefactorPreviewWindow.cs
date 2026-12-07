using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Core.Console;
using AvaloniaGrid = Avalonia.Controls.Grid;

namespace DataSurf.Desktop.Shell.Windows;

/// <summary>
/// 重构 diff 预览：别名补全 / CTE 提取回填编辑器前，左右对照原文与改写结果，
/// 用户可接受（回填改写结果）或拒绝（保留原文）。只做词法对照，不校验语义。
/// </summary>
internal sealed class RefactorPreviewWindow : Window
{
    private RefactorPreviewWindow(RefactorPreview preview)
    {
        Title = "重构预览";
        Width = 720;
        Height = 420;
        CanResize = true;
        Background = Palette.Surface;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var left = Panel("原文", preview.Original);
        var right = Panel("重构后", preview.Rewritten);

        var columns = new AvaloniaGrid
        {
            ColumnDefinitions = new ColumnDefinitions("*,*"),
            RowDefinitions = new RowDefinitions("*"),
            Margin = new Thickness(0, 4, 0, 4),
        };
        columns.Children.Add(left);
        columns.Children.Add(right);
        AvaloniaGrid.SetColumn(left, 0);
        AvaloniaGrid.SetColumn(right, 1);
        AvaloniaGrid.SetColumnSpan(right, 1);

        var notes = new TextBlock
        {
            Text = preview.Notes.Count == 0 ? string.Empty : string.Join("；", preview.Notes),
            FontSize = 11,
            Foreground = Palette.Muted,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 4, 0, 4),
        };

        var reject = new Button { Content = "拒绝", IsCancel = true, MinWidth = 96, Height = 32 };
        var accept = new Button { Content = "接受", IsDefault = true, MinWidth = 104, Height = 32 };
        reject.Click += (_, _) => Close(false);
        accept.Click += (_, _) => Close(true);

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right,
            Children = { reject, accept },
        };

        var content = new StackPanel { Margin = new Thickness(16, 12, 16, 12), Spacing = 8 };
        content.Children.Add(columns);
        content.Children.Add(notes);
        content.Children.Add(actions);
        Content = content;
    }

    private static Control Panel(string caption, string text)
    {
        var header = new TextBlock
        {
            Text = caption,
            FontSize = 11,
            Foreground = Palette.Faint,
            Margin = new Thickness(0, 0, 0, 4),
        };
        var body = new SelectableTextBlock
        {
            Text = text,
            FontFamily = FontFamily.Parse(Palette.MonoFont),
            FontSize = 12,
            Foreground = Palette.Text,
            TextWrapping = TextWrapping.Wrap,
        };
        var border = new Border
        {
            Background = Palette.SurfaceAlt,
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(8),
            Child = new StackPanel { Children = { header, body } },
        };
        var host = new StackPanel { Margin = new Thickness(0, 0, 6, 0) };
        host.Children.Add(border);
        return host;
    }

    /// <summary>弹出预览；返回 true 表示接受改写，false 表示拒绝。</summary>
    public static Task<bool> ShowAsync(Window owner, RefactorPreview preview) =>
        new RefactorPreviewWindow(preview).ShowDialog<bool>(owner);

    /// <summary>自检截图用：直接构造预览窗，不走模态等待。</summary>
    internal static RefactorPreviewWindow Create(RefactorPreview preview) => new(preview);
}
