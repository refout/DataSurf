using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Core.Actions;
using DataSurf.Core.Connections;
using DataSurf.Core.Settings;

namespace DataSurf.Desktop;

/// <summary>
/// 设置页：外观、编辑器、检查开关。只改这些能立刻看到效果的项，
/// 保存后写回 ui.json 并当场生效，不需要重启。
/// </summary>
internal sealed class SettingsWindow : Window
{
    private readonly UiSettings _settings;
    private readonly Action _apply;
    private readonly ComboBox _theme;
    private readonly ComboBox _fontSize;
    private readonly ComboBox _rowLimit;
    private readonly CheckBox _lineNumbers;
    private readonly CheckBox _checkErrors;
    private readonly CheckBox _checkWarnings;

    public SettingsWindow(UiSettings settings, Action apply)
    {
        _settings = settings;
        _apply = apply;

        Title = "设置";
        Width = 520;
        Height = 620;
        CanResize = false;
        Background = Palette.Surface;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        _theme = Choice(new[] { "跟随系统", "深色", "浅色" }, settings.ThemeMode.ToLowerInvariant() switch
        {
            "system" => 0,
            "light" => 2,
            _ => 1,
        });
        _rowLimit = Choice(new[] { "100", "500", "1 000", "5 000" }, settings.DefaultRowLimit switch
        {
            >= 5000 => 3,
            >= 1000 => 2,
            <= 100 => 0,
            _ => 1,
        });
        _fontSize = Choice(new[] { "12", "13", "14", "15" }, Math.Clamp((int)settings.EditorFontSize - 12, 0, 3));

        _lineNumbers = new CheckBox
        {
            Content = "显示行号",
            IsChecked = settings.ShowLineNumbers,
        };
        _checkErrors = new CheckBox
        {
            Content = "检查错误（表名、列名、括号）",
            IsChecked = settings.CheckErrors,
        };
        _checkWarnings = new CheckBox
        {
            Content = "检查关键字拼写（警告）",
            IsChecked = settings.CheckWarnings,
        };

        var folder = ConnectionStore.DefaultDirectory();
        var policy = PolicySettings.Load(folder);
        var openFolder = new Button { Content = "打开目录", VerticalAlignment = VerticalAlignment.Center };
        openFolder.Click += (_, _) =>
        {
            try
            {
                Process.Start(new ProcessStartInfo { FileName = folder, UseShellExecute = true });
            }
            catch (Exception ex)
            {
                Console.WriteLine("OPEN_FOLDER=" + ex.Message);
            }
        };

        var pack = new Button { Content = "团队配置包…", HorizontalAlignment = HorizontalAlignment.Left };
        pack.Click += (_, _) => new ConfigPackWindow(ConnectionStore.Default, CustomActionStore.Default, folder).Show(this);
        var pathRow = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(openFolder, Dock.Right);
        pathRow.Children.Add(openFolder);
        pathRow.Children.Add(new TextBlock
        {
            Text = folder,
            FontSize = 12,
            Foreground = Palette.Muted,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0),
        });

        if (policy.IsLocked("theme"))
        {
            _theme.IsEnabled = false;
            ToolTip.SetTip(_theme, "已被策略文件锁定：" + policy.Value("theme"));
        }

        if (policy.IsLocked("defaultRowLimit"))
        {
            _rowLimit.IsEnabled = false;
            ToolTip.SetTip(_rowLimit, "已被策略文件锁定：" + policy.Value("defaultRowLimit"));
        }

        var save = new Button { Content = "保存", IsDefault = true, MinWidth = 88 };
        var cancel = new Button { Content = "取消", IsCancel = true, MinWidth = 88 };
        save.Click += (_, _) =>
        {
            Save();
            Close();
        };
        cancel.Click += (_, _) => Close();

        var body = new StackPanel
        {
            Spacing = 14,
            Children =
            {
                Section("外观", Row("主题", _theme), new TextBlock
                {
                    Text = policy.IsLocked("theme") ? "已被策略锁定，界面不可改" : string.Empty,
                    FontSize = 11,
                    Foreground = Palette.Faint,
                }),
                Section("编辑器",
                    Row("字号", _fontSize),
                    _lineNumbers,
                    _checkErrors,
                    _checkWarnings),
                Section("数据", Row("默认行数上限", _rowLimit), Row("配置与凭据目录", pathRow), pack),
            },
        };

        var footer = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 16, 0, 0),
            Children = { cancel, save },
        };

        var root = new DockPanel { Margin = new Thickness(20, 16, 20, 16) };
        DockPanel.SetDock(footer, Dock.Bottom);
        root.Children.Add(footer);
        root.Children.Add(new ScrollViewer { Content = body });
        Content = root;
    }

    /// <summary>设置窗只需要一个入口，别处不关心它怎么建。</summary>
    public static Task ShowAsync(Window owner, UiSettings settings, Action apply) =>
        new SettingsWindow(settings, apply).ShowDialog(owner);

    private void Save()
    {
        _settings.ThemeMode = _theme.SelectedIndex switch { 0 => "system", 2 => "light", _ => "dark" };
        _settings.DarkTheme = ThemeManager.ResolveDark(_settings);
        _settings.DefaultRowLimit = (_rowLimit.SelectedItem as string ?? "500").Replace(" ", string.Empty) is var text && int.TryParse(text, out var limit) ? limit : 500;
        _settings.EditorFontSize = 12 + Math.Clamp(_fontSize.SelectedIndex, 0, 3);
        _settings.ShowLineNumbers = _lineNumbers.IsChecked == true;
        _settings.CheckErrors = _checkErrors.IsChecked == true;
        _settings.CheckWarnings = _checkWarnings.IsChecked == true;
        _settings.Save();
        ThemeManager.Apply(_settings);
        _apply();
    }

    private static ComboBox Choice(string[] items, int selected) => new()
    {
        ItemsSource = items,
        SelectedIndex = selected,
        Width = 160,
        HorizontalAlignment = HorizontalAlignment.Left,
    };

    private static Control Section(string title, params Control[] rows)
    {
        var panel = new StackPanel { Spacing = 8 };
        panel.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 12,
            FontWeight = FontWeight.SemiBold,
            Foreground = Palette.Muted,
        });

        foreach (var row in rows)
        {
            panel.Children.Add(row);
        }

        return panel;
    }

    private static Control Row(string label, Control field) => new StackPanel
    {
        Spacing = 4,
        Children =
        {
            new TextBlock { Text = label, FontSize = 12, Foreground = Palette.Muted },
            field,
        },
    };
}





