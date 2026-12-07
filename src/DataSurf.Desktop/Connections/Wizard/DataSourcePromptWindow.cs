using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace DataSurf.Desktop.Connections.Wizard;

/// <summary>
/// 一次性文本输入窗：供“从路径 / 从 URL / 从选中文本”新建数据源时取一段输入。
/// 纯代码赋值，不用数据绑定，NativeAOT 下不触发反射绑定诊断。
/// </summary>
internal sealed class DataSourcePromptWindow : Window
{
    private readonly TextBox _input;

    private DataSourcePromptWindow(string title, string label, string placeholder)
    {
        Title = title;
        Width = 560;
        Height = 240;
        CanResize = false;
        Background = Palette.Surface;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        _input = new TextBox
        {
            PlaceholderText = placeholder,
            FontFamily = new FontFamily(Palette.MonoFont),
            FontSize = 13,
            Margin = new Thickness(0, 6, 0, 0),
        };

        var confirm = new Button { Content = "继续", IsDefault = true, MinWidth = 96 };
        var cancel = new Button { Content = "取消", IsCancel = true, MinWidth = 88 };
        confirm.Click += (_, _) => Close(_input.Text);
        cancel.Click += (_, _) => Close(null);

        Content = new StackPanel
        {
            Margin = new Thickness(20),
            Spacing = 10,
            Children =
            {
                new TextBlock { Text = label, FontSize = 12, Foreground = Palette.TextStrong, TextWrapping = TextWrapping.Wrap },
                _input,
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 8,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Children = { cancel, confirm },
                },
            },
        };
    }

    /// <summary>弹出输入窗；确认返回输入文本，取消返回 null。</summary>
    public static Task<string?> ShowAsync(Window owner, string title, string label, string placeholder) =>
        new DataSourcePromptWindow(title, label, placeholder).ShowDialog<string?>(owner);
}
