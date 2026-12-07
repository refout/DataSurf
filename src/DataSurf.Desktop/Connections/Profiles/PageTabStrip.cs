using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;

namespace DataSurf.Desktop.Connections.Profiles;

/// <summary>
/// 对话框右侧的横向分页条：按钮组维护选中索引，选中变化交回宿主切页。
/// </summary>
internal sealed class PageTabStrip : Panel
{
    private readonly List<Avalonia.Controls.Primitives.ToggleButton> _buttons = new();

    /// <summary>当前选中分页索引；-1 表示未选中。</summary>
    public int SelectedIndex { get; set; } = -1;

    /// <summary>选中分页变化时触发。</summary>
    public event EventHandler? SelectionChanged;

    public PageTabStrip(IReadOnlyList<string> titles, IReadOnlyList<string> icons)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal };
        for (var i = 0; i < titles.Count; i++)
        {
            var index = i;
            var button = new Avalonia.Controls.Primitives.ToggleButton
            {
                MinHeight = 32,
                Padding = new Thickness(12, 0),
                Content = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 8,
                    VerticalAlignment = VerticalAlignment.Center,
                    Children =
                    {
                        Icons.View(icons[i], 16, Palette.Muted),
                        new TextBlock
                        {
                            Text = titles[i],
                            FontSize = 12,
                            VerticalAlignment = VerticalAlignment.Center,
                        },
                    },
                },
            };
            button.Click += (_, _) => Select(index);
            _buttons.Add(button);
            panel.Children.Add(button);
        }

        Children.Add(panel);
    }

    /// <summary>选中指定分页并通知宿主。</summary>
    public void Select(int index)
    {
        SelectedIndex = index;
        for (var i = 0; i < _buttons.Count; i++)
        {
            _buttons[i].IsChecked = i == index;
        }

        SelectionChanged?.Invoke(this, EventArgs.Empty);
    }
}
