using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Abstractions;
using DataSurf.Core.Settings;

namespace DataSurf.Desktop.Grid.Filtering;

/// <summary>计算列/生成列跳过策略：影响 INSERT 列清单与 CSV 导入的目标列选择。</summary>
internal sealed class ResultColumnOptionsWindow : Window
{
    private readonly ToggleButton _skipComputed;
    private readonly ToggleButton _skipGenerated;

    private ResultColumnOptionsWindow(bool skipComputed, bool skipGenerated)
    {
        Title = "列选项";
        Width = 420;
        Height = 260;
        Background = Palette.Background;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        _skipComputed = new ToggleButton
        {
            Content = "跳过计算列（表达式生成的值不写入）",
            IsChecked = skipComputed,
            Margin = new Thickness(0, 4, 0, 0),
        };
        _skipGenerated = new ToggleButton
        {
            Content = "跳过生成列（标识列/数据库自生成列不写入）",
            IsChecked = skipGenerated,
            Margin = new Thickness(0, 4, 0, 0),
        };

        var hint = new TextBlock
        {
            Text = "生成列按标识列识别；计算列依赖表结构元数据，结构不可见时保留开关口径。",
            FontSize = 11,
            Foreground = Palette.Muted,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 12, 0, 0),
        };

        var confirm = new Button { Content = "确定", MinWidth = 88, IsDefault = true };
        confirm.Click += (_, _) => Confirm();
        var cancel = new Button { Content = "取消", MinWidth = 80, IsCancel = true };
        cancel.Click += (_, _) => Close(false);
        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(16, 0, 16, 16),
            Children = { cancel, confirm },
        };

        var rows = new StackPanel { Spacing = 4, Margin = new Thickness(16, 16, 16, 8) };
        rows.Children.Add(_skipComputed);
        rows.Children.Add(_skipGenerated);
        rows.Children.Add(hint);

        var root = new DockPanel();
        DockPanel.SetDock(actions, Dock.Bottom);
        root.Children.Add(actions);
        root.Children.Add(rows);
        Content = root;
    }

    public static Task<bool?> ShowAsync(Window owner)
    {
        var settings = UiSettings.CreateDefault();
        return new ResultColumnOptionsWindow(settings.GridSkipComputedColumns, settings.GridSkipGeneratedColumns)
            .ShowDialog<bool?>(owner);
    }

    /// <summary>当前生效的跳过策略（落盘后的口径）。</summary>
    public static (bool SkipComputed, bool SkipGenerated) LoadPolicy()
    {
        var settings = UiSettings.CreateDefault();
        return (settings.GridSkipComputedColumns, settings.GridSkipGeneratedColumns);
    }

    private void Confirm()
    {
        var settings = UiSettings.CreateDefault();
        settings.GridSkipComputedColumns = _skipComputed.IsChecked == true;
        settings.GridSkipGeneratedColumns = _skipGenerated.IsChecked == true;
        settings.Save();
        Close(true);
    }

    /// <summary>列是否应被跳过。生成列按标识列识别；计算列在无结构元数据时由开关整体保留。</summary>
    public static bool ShouldSkip(ColumnInfo column, bool skipComputed, bool skipGenerated)
    {
        if (skipGenerated && column.IsIdentity)
        {
            return true;
        }

        if (skipComputed && column.TypeName.Contains("generated", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return false;
    }
}
