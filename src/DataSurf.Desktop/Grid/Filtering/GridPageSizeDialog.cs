using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Core.Results;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Grid.Filtering;

/// <summary>
/// 自定义每页行数输入框：确认返回录入的正整数；取消或关闭返回 null。
/// 合法性由 <see cref="GridPageSize.TryParse"/> 复核，非法值在窗内提示且不关闭，当前值不受影响。
/// </summary>
internal sealed class GridPageSizeDialog : Window
{
    private readonly TextBox _value;
    private readonly TextBlock _error;

    private GridPageSizeDialog(int current)
    {
        Title = Ui.T("Grid Page Size Dialog Title");
        Width = 360;
        Height = 200;
        CanResize = false;
        Background = Palette.Background;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        _value = new TextBox
        {
            Text = current > 0 ? current.ToString(CultureInfo.InvariantCulture) : string.Empty,
            Margin = new Thickness(0, 2, 0, 0),
            PlaceholderText = Ui.T("Grid Page Size Input Label"),
        };
        _error = new TextBlock
        {
            FontSize = 11,
            Foreground = Palette.Error,
            IsVisible = false,
            TextWrapping = TextWrapping.Wrap,
        };

        var rows = new StackPanel { Spacing = 8, Margin = new Thickness(16, 16, 16, 8) };
        rows.Children.Add(Row(Ui.T("Grid Page Size Input Label"), _value));
        rows.Children.Add(_error);

        var ok = new Button { Content = Ui.T("OK"), MinWidth = 88, IsDefault = true };
        ok.Click += (_, _) => Confirm();
        var cancel = new Button { Content = Ui.T("Cancel"), MinWidth = 80, IsCancel = true };
        cancel.Click += (_, _) => Close(null);
        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(16, 0, 16, 16),
            Children = { ok, cancel },
        };

        var root = new DockPanel();
        DockPanel.SetDock(actions, Dock.Bottom);
        root.Children.Add(actions);
        root.Children.Add(rows);
        Content = root;

        Opened += (_, _) => _value.Focus();
        _value.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                Confirm();
            }
        };
    }

    public static Task<int?> ShowAsync(Window owner, int current) =>
        new GridPageSizeDialog(current).ShowDialog<int?>(owner);

    private void Confirm()
    {
        if (!GridPageSize.TryParse(_value.Text, out var size))
        {
            _error.Text = Ui.T("Grid Page Size Invalid");
            _error.IsVisible = true;
            return;
        }

        Close(size);
    }

    private static DockPanel Row(string label, Control control)
    {
        var text = new TextBlock
        {
            FontSize = 12,
            Foreground = Palette.Muted,
            VerticalAlignment = VerticalAlignment.Center,
            Width = 96,
        };
        var row = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(text, Dock.Left);
        row.Children.Add(text);
        row.Children.Add(control);
        return row;
    }
}
