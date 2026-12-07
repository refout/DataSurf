using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace DataSurf.Desktop.Shell.Settings;

/// <summary>
/// 设置页共享控件构建：下拉、复选框、文本框、卡片与登记行。
/// 间距只取 4/8/12/16/24 刻度，按钮高 32，图标统一 16。
/// </summary>
internal sealed partial class SettingsWindow
{
    private static ComboBox Choice(string[] items, int selected) => new()
    {
        ItemsSource = items,
        SelectedIndex = Math.Clamp(selected, 0, Math.Max(0, items.Length - 1)),
        Width = 200,
        MinHeight = 32,
        HorizontalAlignment = HorizontalAlignment.Left,
        VerticalAlignment = VerticalAlignment.Center,
    };

    private static CheckBox Check(string label, bool isChecked) => new()
    {
        Content = label,
        IsChecked = isChecked,
        HorizontalAlignment = HorizontalAlignment.Left,
        VerticalAlignment = VerticalAlignment.Center,
        MinHeight = 32,
    };

    private static TextBox TextBoxInput(string value) => new()
    {
        Text = value,
        Width = 200,
        MinHeight = 32,
        HorizontalAlignment = HorizontalAlignment.Left,
        VerticalAlignment = VerticalAlignment.Center,
    };

    private static Border Card(string title, params Control[] rows)
    {
        var panel = new StackPanel { Spacing = 12 };
        panel.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 13,
            FontWeight = FontWeight.SemiBold,
            Foreground = Palette.TextStrong,
            Margin = new Thickness(0, 0, 0, 8),
        });
        foreach (var row in rows)
        {
            panel.Children.Add(row);
        }

        return new Border
        {
            Background = Palette.SurfaceAlt,
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(16),
            Child = panel,
        };
    }

    private static Control Page(params Control[] cards)
    {
        var panel = new StackPanel { Spacing = 12 };
        foreach (var card in cards)
        {
            panel.Children.Add(card);
        }

        return panel;
    }

    private Border RegisterRow(
        string pageKey,
        string label,
        Control field,
        string? lockKey,
        string[] keywords,
        string? hint = null)
    {
        var marker = new Border
        {
            Width = 4,
            Background = Palette.Accent,
            IsVisible = false,
            VerticalAlignment = VerticalAlignment.Stretch,
        };

        var left = new StackPanel
        {
            Spacing = 4,
            Width = 176,
            VerticalAlignment = VerticalAlignment.Center,
        };
        left.Children.Add(new TextBlock
        {
            Text = label,
            FontSize = 12,
            Foreground = Palette.Text,
            VerticalAlignment = VerticalAlignment.Center,
        });
        if (hint is not null)
        {
            left.Children.Add(new TextBlock
            {
                Text = hint,
                FontSize = 11,
                Foreground = Palette.Faint,
                TextWrapping = TextWrapping.Wrap,
            });
        }

        var fieldHost = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 12,
            VerticalAlignment = VerticalAlignment.Center,
        };
        fieldHost.Children.Add(field);

        if (lockKey is not null && SettingLocks.IsLocked(_policy, lockKey))
        {
            field.IsEnabled = false;
            var source = SettingLocks.Source(_policy, lockKey)!;
            fieldHost.Children.Add(LockBadge(source, _policy.Value(lockKey)));
            ToolTip.SetTip(field, "已被" + source + "锁定：" + _policy.Value(lockKey));
        }

        var grid = new Avalonia.Controls.Grid
        {
            ColumnDefinitions = new ColumnDefinitions("4,176,*"),
            Children = { marker, left, fieldHost },
        };
        Avalonia.Controls.Grid.SetColumn(left, 1);
        Avalonia.Controls.Grid.SetColumn(fieldHost, 2);

        var container = new Border { Padding = new Thickness(0, 4), Child = grid };
        var entry = new SettingEntry(pageKey, label, keywords, container, field) { MarkerBar = marker };
        _entries.Add(entry);
        AttachChangeMark(field, entry);
        return container;
    }

    /// <summary>复选框自身带文案，搜索注册时用它的 Content 作为标签；返回包好标记条的行容器。</summary>
    private Control RegisterCheck(string pageKey, CheckBox box, string[] keywords)
    {
        var marker = new Border
        {
            Width = 4,
            Background = Palette.Accent,
            IsVisible = false,
            VerticalAlignment = VerticalAlignment.Stretch,
        };
        var grid = new Avalonia.Controls.Grid
        {
            ColumnDefinitions = new ColumnDefinitions("4,176,*"),
            Children = { marker, box },
        };
        Avalonia.Controls.Grid.SetColumn(box, 2);
        var entry = new SettingEntry(pageKey, box.Content?.ToString() ?? string.Empty, keywords, grid, box)
        {
            MarkerBar = marker,
        };
        _entries.Add(entry);
        AttachChangeMark(box, entry);
        return grid;
    }

    private void AttachChangeMark(Control field, SettingEntry entry)
    {
        var armed = false;
        field.AttachedToVisualTree += (_, _) => armed = true;
        switch (field)
        {
            case ComboBox combo:
                var initialIndex = combo.SelectedIndex;
                combo.SelectionChanged += (_, _) =>
                {
                    if (armed && !_buildingPage && combo.SelectedIndex != initialIndex)
                    {
                        MarkEntryChanged(entry);
                    }
                };

                break;
            case CheckBox check:
                var initialCheck = check.IsChecked;
                check.IsCheckedChanged += (_, _) =>
                {
                    if (armed && !_buildingPage && check.IsChecked != initialCheck)
                    {
                        MarkEntryChanged(entry);
                    }
                };

                break;
            case TextBox textBox:
                var initialText = textBox.Text;
                textBox.TextChanged += (_, _) =>
                {
                    if (armed && !_buildingPage && textBox.Text != initialText)
                    {
                        MarkEntryChanged(entry);
                    }
                };

                break;
        }
    }

    private static Border LockBadge(string source, string? value)
    {
        var badge = new Border
        {
            Padding = new Thickness(8, 4),
            CornerRadius = new CornerRadius(4),
            Background = Palette.AccentSoft,
            Child = new TextBlock
            {
                Text = source,
                FontSize = 10,
                Foreground = Palette.Accent,
            },
        };
        ToolTip.SetTip(badge, value);
        return badge;
    }
}
