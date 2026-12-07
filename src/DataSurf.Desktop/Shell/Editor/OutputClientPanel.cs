using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;

namespace DataSurf.Desktop.Shell.Editor;

/// <summary>
/// Database.Output.ChooseClient 的选择器：列出三个已有输出承载，选中后由外壳投递。
/// 条目顺序与 <see cref="OutputClients.All"/> 一致，不新增外部工具出口。
/// </summary>
internal sealed class OutputClientPanel : Window
{
    private readonly ListBox _list = new() { Width = 380, Height = 180 };
    private readonly List<OutputClient> _items = new();

    private OutputClientPanel()
    {
        Title = "发送到输出客户端";
        Width = 460;
        Height = 300;
        CanResize = false;
        Background = Palette.Surface;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        foreach (var client in OutputClients.All)
        {
            _items.Add(client);
            _list.Items.Add(new StackPanel
            {
                Spacing = 2,
                Children =
                {
                    new TextBlock { Text = client.Title, FontSize = 13, Foreground = Palette.TextStrong },
                    new TextBlock { Text = client.Description, FontSize = 11, Foreground = Palette.Faint },
                },
            });
        }

        if (_list.Items.Count > 0)
        {
            _list.SelectedIndex = 0;
        }

        var cancel = new Button { Content = "取消", IsCancel = true, MinWidth = 80 };
        var ok = new Button { Content = "发送", IsDefault = true, MinWidth = 80 };
        cancel.Click += (_, _) => Close(null);
        ok.Click += (_, _) => Close(SelectedKey);

        var footer = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 10, 0, 0),
            Children = { cancel, ok },
        };

        Content = new StackPanel
        {
            Margin = new Thickness(16),
            Spacing = 10,
            Children =
            {
                new TextBlock { Text = "选择接收输出内容的客户端", FontSize = 12, Foreground = Palette.Muted },
                _list,
                footer,
            },
        };
    }

    private string? SelectedKey =>
        _list.SelectedIndex >= 0 && _list.SelectedIndex < _items.Count
            ? _items[_list.SelectedIndex].Key
            : null;

    /// <summary>模态弹出选择器；取消返回 null。</summary>
    public static Task<string?> ShowAsync(Window owner) =>
        new OutputClientPanel().ShowDialog<string?>(owner);
}
