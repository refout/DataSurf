using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace DataSurf.Desktop.Editors;
/// <summary>只读地摆出一段 SQL，用于从锁等待跳到阻塞语句。</summary>
internal sealed class StatementWindow : Window
{
    private StatementWindow(string title, string statement)
    {
        Title = title;
        Width = 760;
        Height = 320;
        Background = Palette.Surface;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var close = new Button { Content = "关闭", IsDefault = true, IsCancel = true, MinWidth = 88 };
        close.Click += (_, _) => Close();

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 12, 0, 0),
            Children = { close },
        };

        var body = new TextBox
        {
            Text = statement,
            IsReadOnly = true,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            FontFamily = FontFamily.Parse(Palette.MonoFont),
            FontSize = 12,
            VerticalContentAlignment = VerticalAlignment.Top,
        };

        var dock = new DockPanel { Margin = new Thickness(20), LastChildFill = true };
        DockPanel.SetDock(buttons, Dock.Bottom);
        dock.Children.Add(buttons);
        dock.Children.Add(body);
        Content = dock;
    }

    public static Task ShowAsync(Window owner, string title, string statement) =>
        new StatementWindow(title, statement).ShowDialog(owner);
}
