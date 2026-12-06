using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Sql.Structure;

namespace DataSurf.Desktop.Editors;
/// <summary>
/// 参数面板：执行前逐项填值，每项可显式置 NULL。
/// 取消返回 null，调用方据此不执行任何语句。
/// </summary>
internal sealed class ParameterDialog : Window
{
    private readonly List<(string Name, TextBox Box, CheckBox Null)> _fields = new();
    private readonly TaskCompletionSource<IReadOnlyList<ParameterInput>?> _result = new();

    public ParameterDialog(IReadOnlyList<string> keys)
    {
        Title = "参数";
        Width = 460;
        Height = Math.Min(120 + keys.Count * 40, 520);
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = Palette.Background;
        ShowInTaskbar = false;

        var heading = new TextBlock
        {
            Text = "这条语句有 " + keys.Count + " 个参数",
            FontSize = 14,
            FontWeight = FontWeight.SemiBold,
            Foreground = Palette.TextStrong,
        };

        var hint = new TextBlock
        {
            Text = "值作为绑定参数传入，不拼进语句；留空按空字符串，勾 NULL 传 SQL NULL。",
            FontSize = 11,
            Foreground = Palette.Faint,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 4, 0, 10),
        };

        var list = new StackPanel { Spacing = 6 };
        foreach (var key in keys)
        {
            var label = new TextBlock
            {
                Text = int.TryParse(key, out _) ? "参数 " + key : key,
                FontSize = 12,
                Foreground = Palette.Muted,
                Width = 96,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
            };

            var box = new TextBox { PlaceholderText = "值", Width = 240 };
            var isNull = new CheckBox { Content = "NULL", FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
            isNull.IsCheckedChanged += (_, _) => box.IsEnabled = isNull.IsChecked != true;

            var row = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 8,
                Children = { label, box, isNull },
            };

            _fields.Add((key, box, isNull));
            list.Children.Add(row);
        }

        var cancel = new Button { Content = "取消", MinWidth = 80 };
        cancel.Click += (_, _) => Finish(null);

        var run = new Button { Content = "执行", MinWidth = 80 };
        run.Click += (_, _) => Finish(Collect());

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 12, 0, 0),
            Children = { cancel, run },
        };

        var scroll = new ScrollViewer { Content = list, MaxHeight = 320 };
        var body = new DockPanel { Margin = new Thickness(18, 16, 18, 16) };
        DockPanel.SetDock(actions, Dock.Bottom);
        body.Children.Add(actions);
        body.Children.Add(new StackPanel { Children = { heading, hint, scroll } });

        Content = body;
        Closed += (_, _) => Finish(null);
    }

    public Task<IReadOnlyList<ParameterInput>?> Result => _result.Task;

    private IReadOnlyList<ParameterInput> Collect() =>
        _fields
            .Select(field => new ParameterInput(field.Name, field.Box.Text, field.Null.IsChecked == true))
            .ToArray();

    private void Finish(IReadOnlyList<ParameterInput>? inputs)
    {
        if (_result.TrySetResult(inputs))
        {
            Close();
        }
    }
}
