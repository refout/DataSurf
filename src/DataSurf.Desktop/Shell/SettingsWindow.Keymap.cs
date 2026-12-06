using Avalonia.Controls;
using Avalonia.Media;


namespace DataSurf.Desktop.Shell;

internal sealed partial class SettingsWindow
{
    private Control BuildKeymapPage()
    {
        var keymap = Choice(new[] { "默认（F5 执行）", "IDEA（Ctrl+Enter 执行）", "VS Code（Ctrl+Shift+Enter 执行）" }, KeymapIndex(_draft.Keymap));
        keymap.SelectionChanged += (_, _) =>
        {
            _draft.Keymap = keymap.SelectedIndex switch
            {
                1 => "idea",
                2 => "vscode",
                _ => "default",
            };
            MarkDirty();
        };

        return Page(
            Card("键位映射",
                RegisterRow(KeymapPageKey, "映射方案", keymap, "keymap",
                    new[] { "键位", "映射", "keymap", "方案" })),
            Card("执行",
                Shortcut("F5 / Ctrl+Enter", "执行光标处语句"),
                Shortcut("Ctrl+Shift+Enter", "执行整个脚本"),
                Shortcut("Ctrl+Alt+L", "格式化 SQL")),
            Card("导航",
                Shortcut("Ctrl+K", "搜索对象和命令"),
                Shortcut("Ctrl+Space", "打开补全"),
                Shortcut("Ctrl+Shift+H", "本地历史"),
                Shortcut("Ctrl+G", "结果网格转到行"),
                Shortcut("Ctrl+O", "打开 SQL 文件"),
                Shortcut("Ctrl+S", "保存")),
            Card("编辑",
                Shortcut("Ctrl+D", "复制选中或当前行"),
                Shortcut("Ctrl+C", "无选中时复制当前行"),
                Shortcut("Ctrl+Shift+K", "删除当前行"),
                Shortcut("Alt+Up / Alt+Down", "上移 / 下移当前行"),
                Shortcut("Ctrl+/", "切换行注释"),
                Shortcut("Ctrl+Shift+/", "切换块注释")),
            Card("文本操作",
                Shortcut("Ctrl+Shift+U", "切换大小写"),
                Shortcut("Ctrl+Shift+J", "合并行"),
                Shortcut("Ctrl+Alt+Shift+L", "格式化选中/当前语句"),
                Shortcut("Ctrl+Shift+T", "恢复关闭的查询页"),
                Shortcut("Ctrl+Tab", "下一个页签"),
                Shortcut("Ctrl+L", "转到编辑器行")));
    }

    private static int KeymapIndex(string keymap) => keymap.ToLowerInvariant() switch
    {
        "idea" => 1,
        "vscode" => 2,
        _ => 0,
    };

    private static Control Shortcut(string keys, string action)
    {
        var grid = new Avalonia.Controls.Grid
        {
            ColumnDefinitions = new ColumnDefinitions("190,*"),
            Children =
            {
                new SelectableTextBlock
                {
                    Text = keys,
                    FontFamily = FontFamily.Parse(Palette.MonoFont),
                    FontSize = 12,
                    Foreground = Palette.Text,
                },
                new TextBlock
                {
                    Text = action,
                    FontSize = 12,
                    Foreground = Palette.Muted,
                },
            },
        };
        Avalonia.Controls.Grid.SetColumn((Control)grid.Children[1], 1);
        return grid;
    }
}
