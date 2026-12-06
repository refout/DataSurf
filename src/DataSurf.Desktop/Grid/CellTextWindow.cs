using System.Text.Json;
using System.Text.Json.Nodes;
using System.Xml.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;

namespace DataSurf.Desktop.Grid;
/// <summary>单元格最大化：长文本按窗口宽度换行，只读，复制走系统剪贴板。</summary>
internal sealed class CellTextWindow : Window
{
    private readonly string _text;
    private readonly TextBox _body;

    private CellTextWindow(string title, string text, Window owner)
    {
        _text = text;
        Title = title;
        Width = 760;
        Height = 560;
        Background = Palette.Background;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        _body = new TextBox
        {
            Text = text,
            IsReadOnly = true,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            FontFamily = new FontFamily("Cascadia Mono, Consolas, monospace"),
            FontSize = 12,
            Background = Palette.Surface,
            Foreground = Palette.Text,
            Margin = new Thickness(12),
        };

        var wrap = new ToggleButton { Content = "自动换行", IsChecked = true };
        wrap.IsCheckedChanged += (_, _) =>
            _body.TextWrapping = wrap.IsChecked == true ? TextWrapping.Wrap : TextWrapping.NoWrap;

        var format = new Button { Content = "格式化" };
        format.IsEnabled = TryFormat(text, out _);
        format.Click += (_, _) =>
        {
            if (TryFormat(_body.Text ?? _text, out var formatted))
            {
                _body.Text = formatted;
            }
        };

        var copy = new Button { Content = "复制" };
        copy.Click += async (_, _) =>
        {
            await ClipboardText.SetAsync(this, _body.Text ?? _text);
        };

        var close = new Button { Content = "关闭", IsCancel = true };
        close.Click += (_, _) => Close();

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(12, 0, 12, 12),
            Children = { wrap, format },
        };

        if (owner is ShellWindow shell)
        {
            var editor = new Button { Content = "在编辑器中打开" };
            editor.Click += (_, _) =>
            {
                shell.ShowCellTextInEditor(_body.Text ?? _text);
                Close();
            };
            actions.Children.Add(editor);
        }

        actions.Children.Add(copy);
        actions.Children.Add(close);

        var root = new DockPanel();
        DockPanel.SetDock(actions, Dock.Bottom);
        root.Children.Add(actions);
        root.Children.Add(_body);
        Content = root;
    }

    /// <summary>只处理 JSON 与 XML；其他文本原样返回并判为不可格式化。</summary>
    internal static bool TryFormat(string text, out string formatted)
    {
        formatted = text;
        var trimmed = text.Trim();
        if (trimmed.Length == 0)
        {
            return false;
        }

        try
        {
            if (trimmed[0] is '{' or '[')
            {
                var node = JsonNode.Parse(trimmed);
                if (node is null)
                {
                    return false;
                }

                formatted = node.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
                return true;
            }

            if (trimmed[0] == '<' && trimmed.Contains("</", StringComparison.Ordinal))
            {
                formatted = XDocument.Parse(trimmed, LoadOptions.None).ToString();
                return true;
            }
        }
        catch (JsonException)
        {
            return false;
        }
        catch (System.Xml.XmlException)
        {
            return false;
        }

        return false;
    }

    public static void ShowFor(string column, int row, string text, Window owner) =>
        Create(column, row, text, owner).Show(owner);

    /// <summary>工厂：返回窗口实例，便于外壳跟踪并在“关闭最大化查看器”动作里关掉它。</summary>
    internal static CellTextWindow Create(string column, int row, string text, Window owner) =>
        new("单元格 · " + column + " · 第 " + row + " 行", text, owner);
}
