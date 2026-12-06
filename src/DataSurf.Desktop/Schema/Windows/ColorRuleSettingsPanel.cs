using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Core.Schema;
using DataSurf.Core.Settings;

namespace DataSurf.Desktop.Schema.Windows;

/// <summary>
/// 配色规则设置对话框：按对象类型与名称模式批量上色。规则顺序即列表顺序，
/// 先命中者生效；改动写入 <see cref="UiSettings.ColorRules"/> 并落盘，树渲染按规则上色。
/// </summary>
internal sealed class ColorRuleSettingsPanel : Window
{
    private static readonly string[] KindValues = ["", "table", "view", "function", "procedure"];
    private static readonly string[] KindLabels = ["任意类型", "表", "视图", "函数", "过程"];

    private readonly UiSettings _settings;
    private readonly Action<UiSettings>? _onChanged;
    private readonly ListBox _list = new();
    private readonly ComboBox _kindBox;
    private readonly TextBox _patternBox;
    private readonly WrapPanel _swatchHost;
    private readonly TextBlock _status = new();
    private string _selectedColor = ObjectColorTagPanel.Swatches[0];
    private int _selectedIndex = -1;

    private ColorRuleSettingsPanel(Window? owner, UiSettings settings, Action<UiSettings>? onChanged)
    {
        _settings = settings;
        _onChanged = onChanged;

        Title = "配色规则";
        Width = 560;
        Height = 460;
        MinWidth = 440;
        MinHeight = 340;
        Background = Palette.Surface;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        _kindBox = new ComboBox { ItemsSource = KindLabels, SelectedIndex = 0, MinWidth = 110 };
        _patternBox = new TextBox { PlaceholderText = "名称模式，如 demo_*", MinWidth = 180 };
        _swatchHost = new WrapPanel { Margin = new Thickness(0, 4, 0, 4) };
        foreach (var hex in ObjectColorTagPanel.Swatches)
        {
            var swatch = new Border
            {
                Width = 24,
                Height = 24,
                Margin = new Thickness(0, 0, 8, 4),
                CornerRadius = new CornerRadius(6),
                Background = Brush(hex),
                BorderThickness = new Thickness(2),
                BorderBrush = Palette.Border,
                Tag = hex,
            };
            ToolTip.SetTip(swatch, hex);
            var captured = hex;
            swatch.PointerPressed += (_, _) => SelectColor(captured, swatch);
            _swatchHost.Children.Add(swatch);
        }

        var add = MakeButton("新增 / 保存规则", ApplyRule);
        var delete = MakeButton("删除选中", DeleteSelected);
        var close = MakeButton("关闭", Close);

        var editor = new StackPanel
        {
            Spacing = 6,
            Margin = new Thickness(0, 8, 0, 0),
            Children =
            {
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 8,
                    Children = { _kindBox, _patternBox },
                },
                _swatchHost,
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 8,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Children = { add, delete, close },
                },
            },
        };

        _list.Background = Brushes.Transparent;
        _list.SelectionChanged += (_, _) => SelectFromList();

        _status.FontSize = 11;
        _status.Foreground = Palette.Muted;
        _status.Margin = new Thickness(0, 4, 0, 0);

        var root = new DockPanel { Margin = new Thickness(16, 14, 16, 16) };
        DockPanel.SetDock(editor, Dock.Bottom);
        root.Children.Add(editor);
        DockPanel.SetDock(_status, Dock.Bottom);
        root.Children.Add(_status);
        root.Children.Add(_list);
        Content = root;

        RefreshList();
    }

    /// <summary>打开配色规则面板。</summary>
    public static ColorRuleSettingsPanel Show(Window? owner, UiSettings settings, Action<UiSettings>? onChanged)
    {
        var panel = new ColorRuleSettingsPanel(owner, settings, onChanged);
        if (owner is null)
        {
            panel.Show();
        }
        else
        {
            panel.Show(owner);
        }

        return panel;
    }

    internal int RuleCountForTest => _settings.ColorRules.Count;

    internal IReadOnlyList<ColorRule> RulesForTest => _settings.ColorRules;

    internal void AddRuleForTest(string kind, string pattern, string color)
    {
        _settings.ColorRules.Add(new ColorRule(kind, pattern, color));
        _settings.Save();
        RefreshList();
        _onChanged?.Invoke(_settings);
    }

    private void RefreshList()
    {
        _list.ItemsSource = _settings.ColorRules
            .Select(static rule => new ListBoxItem { Tag = rule, Content = BuildRow(rule) })
            .ToArray();
    }

    private static StackPanel BuildRow(ColorRule rule)
    {
        var kindLabel = string.IsNullOrWhiteSpace(rule.Kind) || rule.Kind == "*"
            ? KindLabels[0]
            : rule.Kind;
        return new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Margin = new Thickness(6, 3),
            Children =
            {
                new Avalonia.Controls.Shapes.Ellipse
                {
                    Width = 10,
                    Height = 10,
                    Fill = Brush(rule.Color),
                    VerticalAlignment = VerticalAlignment.Center,
                },
                new TextBlock
                {
                    Text = kindLabel,
                    FontSize = 12,
                    Foreground = Palette.Muted,
                    VerticalAlignment = VerticalAlignment.Center,
                    Width = 72,
                },
                new TextBlock
                {
                    Text = string.IsNullOrWhiteSpace(rule.Pattern) ? "*" : rule.Pattern,
                    FontSize = 13,
                    Foreground = Palette.TextStrong,
                    VerticalAlignment = VerticalAlignment.Center,
                },
            },
        };
    }

    private void SelectColor(string hex, Border swatch)
    {
        _selectedColor = hex;
        foreach (var child in _swatchHost.Children.OfType<Border>())
        {
            child.BorderBrush = ReferenceEquals(child, swatch) ? Palette.TextStrong : Palette.Border;
        }
    }

    private void SelectFromList()
    {
        if (_list.SelectedItem is not ListBoxItem { Tag: ColorRule rule })
        {
            return;
        }

        _selectedIndex = _settings.ColorRules.IndexOf(rule);
        var kindIndex = Array.IndexOf(KindValues, rule.Kind);
        _kindBox.SelectedIndex = kindIndex < 0 ? 0 : kindIndex;
        _patternBox.Text = rule.Pattern;
        _selectedColor = rule.Color;
    }

    private void ApplyRule()
    {
        var kind = KindValues[_kindBox.SelectedIndex < 0 ? 0 : _kindBox.SelectedIndex];
        var pattern = (_patternBox.Text ?? string.Empty).Trim();
        var rule = new ColorRule(kind, pattern, _selectedColor);
        if (_selectedIndex >= 0 && _selectedIndex < _settings.ColorRules.Count)
        {
            _settings.ColorRules[_selectedIndex] = rule;
            _status.Text = "已更新规则：" + Display(rule);
        }
        else
        {
            _settings.ColorRules.Add(rule);
            _status.Text = "已新增规则：" + Display(rule);
        }

        _settings.Save();
        RefreshList();
        _onChanged?.Invoke(_settings);
    }

    private void DeleteSelected()
    {
        if (_selectedIndex < 0 || _selectedIndex >= _settings.ColorRules.Count)
        {
            _status.Text = "先选中一条规则";
            return;
        }

        var removed = _settings.ColorRules[_selectedIndex];
        _settings.ColorRules.RemoveAt(_selectedIndex);
        _selectedIndex = -1;
        _settings.Save();
        RefreshList();
        _status.Text = "已删除规则：" + Display(removed);
        _onChanged?.Invoke(_settings);
    }

    private static string Display(ColorRule rule) =>
        (string.IsNullOrWhiteSpace(rule.Kind) ? "*" : rule.Kind) + " / "
        + (string.IsNullOrWhiteSpace(rule.Pattern) ? "*" : rule.Pattern);

    private static Button MakeButton(string content, Action onClick)
    {
        var button = new Button { Content = content, MinWidth = 96, Margin = new Thickness(0, 0, 8, 0) };
        button.Click += (_, _) => onClick();
        return button;
    }

    private static SolidColorBrush Brush(string hex) =>
        Color.TryParse(hex, out var color) ? new SolidColorBrush(color) : Palette.Faint;
}
