using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;

namespace DataSurf.Desktop.Connections.Dialog;
/// <summary>
/// 分页切换与行、列、分组等静态排版构件；schema 清单在 <see cref="ConnectDialog.Schemas"/> 分部。
/// 间距刻度只取 4/8/12/16/24 px；按钮与输入框高 32 px。
/// </summary>
internal sealed partial class ConnectDialog : Window
{
    private void ShowPage()
    {
        var index = Math.Clamp(_nav.SelectedIndex, 0, _pages.Length - 1);
        for (var i = 0; i < _pages.Length; i++)
        {
            _pages[i].IsVisible = i == index;
        }

        if (index == 4)
        {
            RefreshAdvanced();
        }
    }

    private static ScrollViewer Page(params Control[] children)
    {
        var panel = new StackPanel
        {
            Margin = new Thickness(16),
            Spacing = 12,
        };
        foreach (var child in children)
        {
            panel.Children.Add(child);
        }

        return new ScrollViewer
        {
            Content = panel,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
        };
    }

    private static ScrollViewer Page(string title, string subtitle, params Control[] children)
    {
        var panel = new StackPanel
        {
            Margin = new Thickness(16),
            Spacing = 12,
        };
        panel.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 15,
            FontWeight = FontWeight.SemiBold,
        });
        panel.Children.Add(new TextBlock
        {
            Text = subtitle,
            FontSize = 11,
            Foreground = Palette.Muted,
            TextWrapping = TextWrapping.Wrap,
        });
        foreach (var child in children)
        {
            panel.Children.Add(child);
        }

        return new ScrollViewer
        {
            Content = panel,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
        };
    }

    private static Control Section(string title, params Control[] children)
    {
        var panel = new StackPanel { Spacing = 8 };
        panel.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 12,
            FontWeight = FontWeight.SemiBold,
            Foreground = Palette.Text,
        });
        foreach (var child in children)
        {
            panel.Children.Add(child);
        }

        return panel;
    }

    private static Border Divider() => new()
    {
        Height = 1,
        Background = Palette.Border,
        Margin = new Thickness(0, 8),
    };

    private static TextBlock Note(string text) => new()
    {
        Text = text,
        FontSize = 11,
        Foreground = Palette.Faint,
        TextWrapping = TextWrapping.Wrap,
        Margin = new Thickness(0, 4, 0, 0),
    };

    private static StackPanel Group(params Control[] children)
    {
        var panel = new StackPanel { Spacing = 8 };
        foreach (var child in children)
        {
            panel.Children.Add(child);
        }

        return panel;
    }

    private static Control Pair(string leftLabel, Control left, string rightLabel, Control right, double rightWidth)
    {
        var row = new Avalonia.Controls.Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,12," + rightWidth),
        };

        var first = Row(leftLabel, left);
        Avalonia.Controls.Grid.SetColumn(first, 0);
        row.Children.Add(first);

        var second = Row(rightLabel, right);
        Avalonia.Controls.Grid.SetColumn(second, 2);
        row.Children.Add(second);
        return row;
    }

    private static Control Row(string label, Control field)
    {
        field.HorizontalAlignment = HorizontalAlignment.Stretch;
        return new StackPanel
        {
            Spacing = 4,
            Children =
            {
                new TextBlock { Text = label, FontSize = 12, Foreground = Palette.Muted },
                field,
            },
        };
    }

    /// <summary>多行输入：启动脚本、VM options 这类长文本用。</summary>
    private static TextBox Multiline(string? text, string placeholder) => new()
    {
        Text = text ?? string.Empty,
        PlaceholderText = placeholder,
        AcceptsReturn = true,
        TextWrapping = TextWrapping.Wrap,
        MinHeight = 64,
        HorizontalAlignment = HorizontalAlignment.Stretch,
    };

    /// <summary>文件路径一行：文本框加“浏览…”，选完回填绝对路径。</summary>
    private Control PathRow(string label, TextBox field)
    {
        var browse = new Button
        {
            Content = "浏览…",
            Height = 32,
            MinHeight = 32,
            Padding = new Thickness(12, 0),
        };
        browse.Click += async (_, _) =>
        {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = label,
                AllowMultiple = false,
            });
            if (files.Count > 0 && files[0].TryGetLocalPath() is { } path)
            {
                field.Text = path;
            }
        };

        var line = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(browse, Dock.Right);
        line.Children.Add(browse);
        field.Margin = new Thickness(0, 0, 8, 0);
        line.Children.Add(field);
        return Row(label, line);
    }
}
