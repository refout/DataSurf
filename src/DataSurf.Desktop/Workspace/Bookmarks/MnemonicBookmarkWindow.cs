using Avalonia;
using Avalonia.Controls;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Workspace.Bookmarks;

/// <summary>
/// 助记符书签选择窗：列出 A–Z，已占用的字母标注行号，点击后把当前行记到该字母槽。
/// </summary>
internal sealed partial class MnemonicBookmarkWindow : Window
{
    private readonly Action<char> _pick;
    private readonly WrapPanel _panel = new();

    public MnemonicBookmarkWindow(IReadOnlyDictionary<char, int> occupied, Action<char> pick)
    {
        _pick = pick;
        Title = Ui.T("Mnemonic Bookmark");
        Width = 420;
        Height = 260;
        MinWidth = 360;
        MinHeight = 200;
        Background = Palette.Surface;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        foreach (var letter in BookmarkMnemonic.Letters)
        {
            var captured = letter;
            // 记忆键是 44px 方键帽，不继承标准文本按钮 72 最小宽；本地 MinWidth=0 让位。
            var button = new Button { Width = 44, MinWidth = 0, Height = 32, Margin = new Thickness(0, 0, 8, 8), Content = captured.ToString() };
            if (occupied.TryGetValue(letter, out var line))
            {
                ToolTip.SetTip(button, Ui.T("Slot Occupied", line));
            }

            button.Click += (_, _) => Pick(captured);
            _panel.Children.Add(button);
        }

        var hint = new TextBlock
        {
            Text = Ui.T("Mnemonic Hint"),
            FontSize = 11,
            Foreground = Palette.Faint,
            Margin = new Thickness(12, 12, 12, 6),
        };
        var scroll = new ScrollViewer { Content = _panel, Padding = new Thickness(12, 0, 12, 12) };

        var body = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(hint, Dock.Top);
        body.Children.Add(hint);
        body.Children.Add(scroll);
        Content = body;
    }


    private void Pick(char letter)
    {
        _pick(BookmarkMnemonic.Normalize(letter));
        Close();
    }
}
