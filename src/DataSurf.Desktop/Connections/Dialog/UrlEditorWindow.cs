using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Connections.Dialog;

/// <summary>
/// JDBC URL 展开编辑器：对标 DataGrip <c>ExpandableEditorSupport</c> 弹出的展开编辑器
/// （<c>initPopupEditor</c> 开启软换行）。确认回传编辑后文本，取消返回 null。
/// </summary>
internal sealed class UrlEditorWindow : Window
{
    private readonly TextBox _editor;

    private UrlEditorWindow(string title, string url)
    {
        Title = title;
        Width = 640;
        Height = 320;
        Background = Palette.Surface;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        _editor = new TextBox
        {
            Text = url ?? string.Empty,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            FontFamily = new FontFamily(Palette.MonoFont),
            FontSize = 12,
            VerticalContentAlignment = VerticalAlignment.Top,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };

        var confirm = new Button { Content = Ui.T("OK"), IsDefault = true, MinWidth = 96 };
        var cancel = new Button { Content = Ui.T("Cancel"), IsCancel = true, MinWidth = 88 };
        confirm.Click += (_, _) => Close(_editor.Text);
        cancel.Click += (_, _) => Close(null);

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 12, 0, 0),
            Children = { cancel, confirm },
        };

        var dock = new DockPanel { Margin = new Thickness(20), LastChildFill = true };
        DockPanel.SetDock(buttons, Dock.Bottom);
        dock.Children.Add(buttons);
        dock.Children.Add(_editor);
        Content = dock;
    }

    /// <summary>弹出展开编辑器；确认返回编辑后文本，取消返回 null。</summary>
    public static Task<string?> ShowAsync(Window owner, string title, string url) =>
        new UrlEditorWindow(title, url).ShowDialog<string?>(owner);
}
