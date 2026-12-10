using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Core.Settings;
using DataSurf.Desktop.Shell.Settings.Pages;

namespace DataSurf.Desktop.Shell.Settings;

/// <summary>
/// 设置页宿主/装配层：持有页面目录引用、已迁移页面实例、登记条目与当前页状态；
/// 已迁移页面经 <see cref="ISettingsPage"/> 契约装配，旧路径页面由窗体回调构建。
/// 外壳（导航、标题、页宿主容器、Footer、草稿提交）仍在 <see cref="SettingsWindow"/>。
/// </summary>
internal sealed class SettingsWindowHost
{
    private readonly SettingsWindow _window;
    private readonly Func<string, Control> _legacyBuilder;
    private readonly Dictionary<string, Control> _pages = new(StringComparer.Ordinal);
    private readonly List<SettingsWindow.SettingEntry> _entries = new();
    private readonly Dictionary<string, ISettingsPage> _migrated = new(StringComparer.Ordinal);
    private bool _buildingPage;
    private string _currentKey = SettingsWindow.AppearancePageKey;

    internal SettingsWindowHost(
        SettingsWindow window,
        Draft draft,
        PolicySettings policy,
        string dataFolder,
        Func<string, Control> legacyBuilder)
    {
        _window = window;
        Draft = draft;
        Policy = policy;
        DataFolder = dataFolder;
        _legacyBuilder = legacyBuilder;
        Context = new SettingsPageContext(this);

        _migrated[SettingsWindow.DiagnosticsPageKey] = new DiagnosticsPage();
        _migrated[SettingsWindow.AppearancePageKey] = new AppearancePage();
    }

    internal Draft Draft { get; }

    internal PolicySettings Policy { get; }

    internal string DataFolder { get; }

    internal Window Owner => _window;

    internal SettingsPageContext Context { get; }

    internal IReadOnlyList<SettingsWindow.SettingPage> Catalog => SettingsWindow.Pages;

    internal IReadOnlyList<SettingsWindow.SettingEntry> Entries => _entries;

    internal string CurrentKey => _currentKey;

    /// <summary>外观页密度下拉与网格页行高下拉的双向桥接引用；两页都迁出后再收口。</summary>
    internal ComboBox? DensityField { get; set; }

    internal ComboBox? GridRowHeightField { get; set; }

    internal event Action? DirtyChanged;

    internal void BuildAll()
    {
        foreach (var page in Catalog)
        {
            _pages[page.Key] = Build(page.Key);
        }
    }

    internal bool TryGetPage(string key, out Control page) => _pages.TryGetValue(key, out page!);

    /// <summary>取已迁移页的强类型实例；未迁出或类型不符时返回空。</summary>
    internal T? MigratedPage<T>(string key) where T : class, ISettingsPage =>
        _migrated.TryGetValue(key, out var page) ? page as T : null;

    internal void SetCurrentKey(string key) => _currentKey = key;

    /// <summary>重建指定页：清掉该页旧条目后重新构建，并替换注册表中的页面控件。</summary>
    internal Control Rebuild(string key)
    {
        _entries.RemoveAll(entry => entry.PageKey == key);
        var rebuilt = Build(key);
        _pages[key] = rebuilt;
        return rebuilt;
    }

    /// <summary>重建全部页面：全局恢复默认后让各页控件同步回出厂口径。</summary>
    internal void RebuildAll()
    {
        foreach (var page in Catalog)
        {
            Rebuild(page.Key);
        }
    }

    internal void MarkDirty() => DirtyChanged?.Invoke();

    internal void MarkEntryChanged(SettingsWindow.SettingEntry entry)
    {
        if (_buildingPage)
        {
            return;
        }

        entry.Changed = true;
        if (entry.MarkerBar is not null)
        {
            entry.MarkerBar.IsVisible = true;
        }

        MarkDirty();
    }

    internal void ClearMarkers()
    {
        foreach (var entry in _entries)
        {
            entry.Changed = false;
            if (entry.MarkerBar is not null)
            {
                entry.MarkerBar.IsVisible = false;
            }
        }
    }

    internal void AddEntry(SettingsWindow.SettingEntry entry) => _entries.Add(entry);

    private Control Build(string key)
    {
        _buildingPage = true;
        try
        {
            return _migrated.TryGetValue(key, out var page)
                ? page.BuildContent(Context)
                : _legacyBuilder(key);
        }
        finally
        {
            _buildingPage = false;
        }
    }

    internal static ComboBox Choice(string[] items, int selected) => new()
    {
        ItemsSource = items,
        SelectedIndex = Math.Clamp(selected, 0, Math.Max(0, items.Length - 1)),
        Width = 200,
        MinHeight = 32,
        HorizontalAlignment = HorizontalAlignment.Left,
        VerticalAlignment = VerticalAlignment.Center,
    };

    internal static CheckBox Check(string label, bool isChecked) => new()
    {
        Content = label,
        IsChecked = isChecked,
        HorizontalAlignment = HorizontalAlignment.Left,
        VerticalAlignment = VerticalAlignment.Center,
        MinHeight = 32,
    };

    internal static TextBox TextBoxInput(string value) => new()
    {
        Text = value,
        Width = 200,
        MinHeight = 32,
        HorizontalAlignment = HorizontalAlignment.Left,
        VerticalAlignment = VerticalAlignment.Center,
    };

    internal static Border Card(string title, params Control[] rows)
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

    internal static Control Page(params Control[] cards)
    {
        var panel = new StackPanel { Spacing = 12 };
        foreach (var card in cards)
        {
            panel.Children.Add(card);
        }

        return panel;
    }

    internal Border RegisterRow(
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

        if (lockKey is not null && SettingLocks.IsLocked(Policy, lockKey))
        {
            field.IsEnabled = false;
            var source = SettingLocks.Source(Policy, lockKey)!;
            fieldHost.Children.Add(LockBadge(source, Policy.Value(lockKey)));
            ToolTip.SetTip(field, "已被" + source + "锁定：" + Policy.Value(lockKey));
        }

        var grid = new Avalonia.Controls.Grid
        {
            ColumnDefinitions = new ColumnDefinitions("4,176,*"),
            Children = { marker, left, fieldHost },
        };
        Avalonia.Controls.Grid.SetColumn(left, 1);
        Avalonia.Controls.Grid.SetColumn(fieldHost, 2);

        var container = new Border { Padding = new Thickness(0, 4), Child = grid };
        var entry = new SettingsWindow.SettingEntry(pageKey, label, keywords, container, field) { MarkerBar = marker };
        _entries.Add(entry);
        AttachChangeMark(field, entry);
        return container;
    }

    /// <summary>复选框自身带文案，搜索注册时用它的 Content 作为标签；返回包好标记条的行容器。</summary>
    internal Control RegisterCheck(string pageKey, CheckBox box, string[] keywords)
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
        var entry = new SettingsWindow.SettingEntry(pageKey, box.Content?.ToString() ?? string.Empty, keywords, grid, box)
        {
            MarkerBar = marker,
        };
        _entries.Add(entry);
        AttachChangeMark(box, entry);
        return grid;
    }

    private void AttachChangeMark(Control field, SettingsWindow.SettingEntry entry)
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
