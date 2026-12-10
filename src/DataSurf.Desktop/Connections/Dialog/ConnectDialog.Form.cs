using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Styling;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Connections.Dialog;
/// <summary>
/// 分页切换与行、列、分组等静态排版构件；schema 清单在 <see cref="ConnectDialog.Schemas"/> 分部。
/// 间距刻度只取 4/8/12/16/24 px；按钮与输入框高 32 px。
/// </summary>
internal sealed partial class ConnectDialog : Window
{
    private Button? _urlExpandButton;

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

    private static Control Pair(string leftLabel, Control left, string? rightLabel, Control right, double rightWidth)
        => Pair(leftLabel, left, rightLabel, right, rightWidth, ConnectDialogParity.LabelColumnWidth);

    private static Control Pair(string leftLabel, Control left, string? rightLabel, Control right, double rightWidth, double labelWidth)
    {
        left.VerticalAlignment = VerticalAlignment.Center;
        right.VerticalAlignment = VerticalAlignment.Center;
        var grid = new Avalonia.Controls.Grid
        {
            ColumnDefinitions = new ColumnDefinitions(labelWidth + ",*,Auto," + rightWidth),
        };

        var firstLabel = MakeLabel(leftLabel);
        Avalonia.Controls.Grid.SetColumn(firstLabel, 0);
        Avalonia.Controls.Grid.SetColumn(left, 1);
        grid.Children.Add(firstLabel);
        grid.Children.Add(left);

        if (!string.IsNullOrEmpty(rightLabel))
        {
            var secondLabel = MakeLabel(rightLabel);
            secondLabel.Margin = new Thickness(ConnectDialogParity.LabelRightInset, 0, ConnectDialogParity.LabelRightInset, 0);
            Avalonia.Controls.Grid.SetColumn(secondLabel, 2);
            grid.Children.Add(secondLabel);
        }

        Avalonia.Controls.Grid.SetColumn(right, 3);
        grid.Children.Add(right);
        return grid;
    }

    private static TextBlock MakeLabel(string text) => new()
    {
        Text = text,
        FontSize = 12,
        Foreground = Palette.Muted,
        VerticalAlignment = VerticalAlignment.Center,
        HorizontalAlignment = HorizontalAlignment.Right,
        MinWidth = ConnectDialogParity.LabelColumnWidth,
        Margin = new Thickness(0, 0, ConnectDialogParity.LabelRightInset, 0),
    };

    private static Control Row(string label, Control field)
    {
        field.VerticalAlignment = VerticalAlignment.Center;
        var grid = new Avalonia.Controls.Grid
        {
            // 标签列共享固定宽（最小 88），保证同行字段左缘对齐；超长标签行走 WideLabelRow。
            ColumnDefinitions = new ColumnDefinitions(ConnectDialogParity.LabelColumnWidth + ",*"),
        };
        var labelBlock = MakeLabel(label);
        Avalonia.Controls.Grid.SetColumn(labelBlock, 0);
        Avalonia.Controls.Grid.SetColumn(field, 1);
        grid.Children.Add(labelBlock);
        grid.Children.Add(field);
        return grid;
    }

    /// <summary>
    /// 长标签行：标签列按标签自身 preferred width 放开（含右内边距），避免长标签被固定标签列裁切；
    /// 字段仍占剩余宽度。用于「初始化脚本：」这类标签偏长的选项行。
    /// </summary>
    private static Control WideLabelRow(string label, Control field)
    {
        field.VerticalAlignment = VerticalAlignment.Center;
        var labelBlock = MakeLabel(label);
        labelBlock.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var labelWidth = labelBlock.DesiredSize.Width + ConnectDialogParity.LabelRightInset;
        var grid = new Avalonia.Controls.Grid
        {
            ColumnDefinitions = new ColumnDefinitions(labelWidth + ",*"),
        };
        Avalonia.Controls.Grid.SetColumn(labelBlock, 0);
        Avalonia.Controls.Grid.SetColumn(field, 1);
        grid.Children.Add(labelBlock);
        grid.Children.Add(field);
        return grid;
    }

    /// <summary>
    /// 分段按钮组：≤3 个选项时用并排分段控件（对标 DataGrip createModelSwitcher 的 SegmentedButton 分支）；
    /// 选中段浅底 + 边框，未选段透明。切换回调回传选中下标。
    /// </summary>
    private static Control BuildSegmented(IReadOnlyList<string> options, int selectedIndex, Action<int> onChanged)
    {
        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 2,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var buttons = new List<Button>();
        Button? selected = null;

        void ApplyVisual()
        {
            foreach (var button in buttons)
            {
                var on = ReferenceEquals(button, selected);
                if (on)
                {
                    button.Background = new SolidColorBrush(ConnectDialogParity.SelectionBackground);
                    button.BorderBrush = Palette.Border;
                    button.Foreground = new SolidColorBrush(ConnectDialogParity.SelectionText);
                }
                else
                {
                    button.ClearValue(Button.BackgroundProperty);
                    button.BorderBrush = Brushes.Transparent;
                    button.Foreground = Palette.Text;
                }
            }
        }

        for (var i = 0; i < options.Count; i++)
        {
            var index = i;
            var button = new Button
            {
                Content = options[i],
                Padding = new Thickness(10, 4),
                MinHeight = 24,
                VerticalAlignment = VerticalAlignment.Center,
                CornerRadius = new CornerRadius(3),
                BorderThickness = new Thickness(1),
            };
            button.Classes.Add("dlg-segment");
            button.Click += (_, _) =>
            {
                selected = button;
                ApplyVisual();
                onChanged(index);
            };
            buttons.Add(button);
            row.Children.Add(button);
        }

        selected = buttons.Count > selectedIndex ? buttons[selectedIndex] : buttons.FirstOrDefault();
        ApplyVisual();

        return new Border
        {
            Child = row,
            Background = Brushes.Transparent,
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(5),
            Padding = new Thickness(2),
            HorizontalAlignment = HorizontalAlignment.Left,
        };
    }

    /// <summary>多行输入：启动脚本这类长文本用。</summary>
    private static TextBox Multiline(string? text, string placeholder) => new()
    {
        Text = text ?? string.Empty,
        PlaceholderText = placeholder,
        AcceptsReturn = true,
        TextWrapping = TextWrapping.Wrap,
        MinHeight = 64,
        HorizontalAlignment = HorizontalAlignment.Stretch,
    };

    /// <summary>JDBC URL 紧凑多行域：内部高 21px 起步、可增长（对照表附录 D 矮框口径）。</summary>
    private static TextBox UrlField(string? text, string placeholder) => new()
    {
        Text = text ?? string.Empty,
        PlaceholderText = placeholder,
        AcceptsReturn = true,
        TextWrapping = TextWrapping.Wrap,
        MinHeight = ConnectDialogParity.CompactFieldInteriorHeight + 4,
        HorizontalAlignment = HorizontalAlignment.Stretch,
    };

    /// <summary>JDBC URL 行：紧凑多行域 + 右端展开按钮（对标 ExpandableEditorSupport 的展开扩展）。</summary>
    private Control UrlRow(TextBox field)
    {
        var expand = new Button
        {
            Content = Icons.View("expand-component", 16, Palette.Muted),
            Height = 32,
            MinHeight = 32,
            Padding = new Thickness(8, 0),
        };
        expand.Classes.Add("dlg-icon");
        ToolTip.SetTip(expand, Ui.T("Url Expand Button"));
        expand.Click += async (_, _) =>
        {
            var edited = await UrlEditorWindow.ShowAsync(this, Ui.T("Url Expand Button"), field.Text ?? string.Empty);
            if (edited is not null)
            {
                field.Text = edited;
                MarkDirty();
            }
        };
        _urlExpandButton = expand;

        var line = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(expand, Dock.Right);
        line.Children.Add(expand);
        field.Margin = new Thickness(0, 0, 8, 0);
        line.Children.Add(field);
        return Row(Ui.T("Connect Dialog Jdbc Url"), line);
    }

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

    /// <summary>注册对话框作用域内的悬停样式规则；在构造函数把控件建好后调用一次。</summary>
    private void RegisterInteractionStyles()
    {
        // 图标工具按钮（左栏工具条、侧栏图标轨、URL 展开）：常态透明无边框，悬停浅底。
        // 悬停底色直接刷模板内 PART_ContentPresenter——主题模板在悬停态会用自己的资源覆盖
        // presenter 底色，只设 Button.Background 透不下去。
        Styles.Add(new Style(x => x.OfType<Button>().Class("dlg-icon"))
        {
            Setters =
            {
                new Setter(Button.MinWidthProperty, 0.0),
                new Setter(Button.BackgroundProperty, Brushes.Transparent),
                new Setter(Button.BorderThicknessProperty, new Thickness(0)),
                new Setter(Button.CornerRadiusProperty, new CornerRadius(4)),
                new Setter(Button.HorizontalContentAlignmentProperty, HorizontalAlignment.Center),
                new Setter(Button.VerticalContentAlignmentProperty, VerticalAlignment.Center),
            },
        });
        Styles.Add(new Style(
            x => x.OfType<Button>().Class("dlg-icon").Class(":pointerover")
                .Template().OfType<ContentPresenter>().Name("PART_ContentPresenter"))
        {
            Setters = { new Setter(ContentPresenter.BackgroundProperty, Palette.RowHover) },
        });

        // 列表条目行：常态透明，悬停浅底；选中行由实例本地值覆盖，悬停不改选中底色。
        Styles.Add(new Style(x => x.OfType<Border>().Class("dlg-row"))
        {
            Setters = { new Setter(Border.BackgroundProperty, Brushes.Transparent) },
        });
        Styles.Add(new Style(x => x.OfType<Border>().Class("dlg-row").Class(":pointerover"))
        {
            Setters = { new Setter(Border.BackgroundProperty, Palette.RowHover) },
        });

        // 分段按钮：未选段透明，悬停浅底；选中段同样由实例本地值覆盖。
        Styles.Add(new Style(x => x.OfType<Button>().Class("dlg-segment"))
        {
            Setters = { new Setter(Button.BackgroundProperty, Brushes.Transparent) },
        });
        Styles.Add(new Style(
            x => x.OfType<Button>().Class("dlg-segment").Class(":pointerover")
                .Template().OfType<ContentPresenter>().Name("PART_ContentPresenter"))
        {
            Setters = { new Setter(ContentPresenter.BackgroundProperty, Palette.RowHover) },
        });

        // 链接按钮：常态强调色前景，悬停换强前景并给内容文字加下划线；
        // 链接不继承标准文本按钮 72 最小宽，让位回 0（同纯图标按钮口径）。
        Styles.Add(new Style(x => x.OfType<Button>().Class("dlg-link"))
        {
            Setters =
            {
                new Setter(Button.MinWidthProperty, 0.0),
                new Setter(Button.BackgroundProperty, Brushes.Transparent),
                new Setter(Button.BorderThicknessProperty, new Thickness(0)),
                new Setter(Button.ForegroundProperty, Palette.Accent),
            },
        });
        Styles.Add(new Style(x => x.OfType<Button>().Class("dlg-link").Class(":pointerover"))
        {
            Setters =
            {
                new Setter(Button.ForegroundProperty, Palette.TextStrong),
                // 全局文本按钮悬停浅底不接管链接：链接悬停保持透明底，只换前景与下划线。
                new Setter(Button.BackgroundProperty, Brushes.Transparent),
            },
        });
        Styles.Add(new Style(
            x => x.OfType<Button>().Class("dlg-link").Class(":pointerover")
                .Template().OfType<ContentPresenter>().Name("PART_ContentPresenter"))
        {
            Setters =
            {
                new Setter(ContentPresenter.ForegroundProperty, Palette.TextStrong),
                new Setter(ContentPresenter.BackgroundProperty, Brushes.Transparent),
            },
        });
        Styles.Add(new Style(x => x.OfType<Button>().Class("dlg-link").Class(":pointerover").Descendant().OfType<TextBlock>())
        {
            Setters =
            {
                new Setter(TextBlock.ForegroundProperty, Palette.TextStrong),
                new Setter(TextBlock.TextDecorationsProperty, TextDecorations.Underline),
            },
        });
    }

    /// <summary>构造一个对话框链接按钮：内容为 TextBlock，前景/下划线由 <c>dlg-link</c> 悬停样式接管。</summary>
    private static Button CreateLinkButton(string text, HorizontalAlignment horizontalAlignment)
    {
        var button = new Button
        {
            Content = new TextBlock { Text = text },
            Padding = new Thickness(12, 0),
            HorizontalAlignment = horizontalAlignment,
            VerticalAlignment = VerticalAlignment.Center,
        };
        button.Classes.Add("dlg-link");
        return button;
    }
}
