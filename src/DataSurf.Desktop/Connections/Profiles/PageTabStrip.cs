using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using FluentIcons.Avalonia.Fluent;
using DataSurf.Desktop.Shell.Chrome;

namespace DataSurf.Desktop.Connections.Profiles;

/// <summary>
/// 对话框右侧的横向分页条：按钮组维护选中索引，选中变化交回宿主切页。
/// 选中态按主题分列：浅色照 DataGrip 实拍浅蓝底 + 近黑字 + 强调蓝图标；
/// 深色深底浅字，前景对底色对比度 ≥4.5:1。
/// </summary>
internal sealed class PageTabStrip : Panel
{
    private readonly List<ToggleButton> _buttons = new();
    private readonly List<FluentIcon> _icons = new();
    private readonly List<TextBlock> _labels = new();
    private int _hovered = -1;

    /// <summary>当前选中分页索引；-1 表示未选中。</summary>
    public int SelectedIndex { get; set; } = -1;

    /// <summary>选中分页变化时触发。</summary>
    public event EventHandler? SelectionChanged;

    public PageTabStrip(IReadOnlyList<string> titles, IReadOnlyList<string> icons)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
        for (var i = 0; i < titles.Count; i++)
        {
            var index = i;
            var icon = (FluentIcon)Icons.View(icons[i], 16, Palette.Muted);
            var label = new TextBlock
            {
                Text = titles[i],
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center,
            };
            var button = new ToggleButton
            {
                MinHeight = 32,
                Padding = new Thickness(12, 0),
                Content = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 8,
                    VerticalAlignment = VerticalAlignment.Center,
                    Children = { icon, label },
                },
            };
            button.Click += (_, _) => Select(index);
            button.PointerEntered += (_, _) => { _hovered = index; ApplyVisual(); };
            button.PointerExited += (_, _) => { _hovered = -1; ApplyVisual(); };
            _buttons.Add(button);
            _icons.Add(icon);
            _labels.Add(label);
            panel.Children.Add(button);
        }

        Children.Add(panel);
        ApplyVisual();
    }

    /// <summary>选中指定分页并通知宿主。</summary>
    public void Select(int index)
    {
        SelectedIndex = index;
        for (var i = 0; i < _buttons.Count; i++)
        {
            _buttons[i].IsChecked = i == index;
        }

        ApplyVisual();
        SelectionChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>按选中/悬停状态刷新每个按钮的底色、文字与图标前景。</summary>
    private void ApplyVisual()
    {
        for (var i = 0; i < _buttons.Count; i++)
        {
            var button = _buttons[i];
            var selected = i == SelectedIndex;
            var hovered = i == _hovered;

            if (selected)
            {
                button.Background = Palette.PillSelectedBackground;
                button.Foreground = Palette.PillSelectedForeground;
                _icons[i].Foreground = Palette.PillSelectedIcon;
            }
            else
            {
                button.Background = hovered ? Palette.TabHover : Brushes.Transparent;
                button.Foreground = Palette.Muted;
                _icons[i].Foreground = Palette.Muted;
            }

            _labels[i].Foreground = button.Foreground;
            button.BorderThickness = new Thickness(0);
            button.CornerRadius = new CornerRadius(6);
        }
    }

    /// <summary>测试钩子：全部页签按钮，按索引取。</summary>
    internal IReadOnlyList<ToggleButton> ButtonsForTest => _buttons;

    /// <summary>测试钩子：指定索引按钮上的图标。</summary>
    internal FluentIcon IconForTest(int index) => _icons[index];

    /// <summary>测试钩子：指定索引按钮上的文字块。</summary>
    internal TextBlock LabelForTest(int index) => _labels[index];
}
