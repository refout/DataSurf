using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Core.Schema;
using DataSurf.Core.Settings;

namespace DataSurf.Desktop.Schema.Windows;

/// <summary>
/// 对象标记色面板：给 schema/表选颜色标签，配置传播规则与跨数据源共享；
/// 选中即写入 <see cref="UiSettings.ObjectColorTags"/> 并落盘，重启后保留。
/// </summary>
internal sealed class ObjectColorTagPanel : Window
{
    private readonly ObjectRef _reference;
    private readonly UiSettings _settings;
    private readonly Action<UiSettings>? _onChanged;
    private readonly TextBlock _status = new();

    /// <summary>可选标记色板：红 / 橙 / 黄 / 绿 / 青 / 蓝 / 紫 / 灰。</summary>
    internal static IReadOnlyList<string> Swatches { get; } =
    [
        "#DB5C5C", "#E8863A", "#D6AE58", "#5FAF5F",
        "#2AACB8", "#3574F0", "#C77DBB", "#9A9EA6",
    ];

    private ObjectColorTagPanel(Window? owner, ObjectRef reference, UiSettings settings, Action<UiSettings>? onChanged)
    {
        _reference = reference;
        _settings = settings;
        _onChanged = onChanged;

        Title = "标记色 · " + reference.Name;
        Width = 420;
        Height = 320;
        MinWidth = 360;
        MinHeight = 280;
        Background = Palette.Surface;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var caption = new TextBlock
        {
            Text = string.IsNullOrWhiteSpace(reference.Container)
                ? reference.Name
                : reference.Container + "." + reference.Name,
            FontSize = 12,
            Foreground = Palette.Muted,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 10),
        };

        var swatchHost = new WrapPanel { Margin = new Thickness(0, 4, 0, 12) };
        var currentKey = ObjectTagKeys.ColorObject(reference.Container, reference.Name);
        foreach (var hex in Swatches)
        {
            var swatch = new Border
            {
                Width = 26,
                Height = 26,
                Margin = new Thickness(0, 0, 10, 6),
                CornerRadius = new CornerRadius(6),
                Background = Brush(hex),
                BorderThickness = new Thickness(2),
                BorderBrush = Palette.Border,
                Tag = hex,
            };
            ToolTip.SetTip(swatch, hex);
            swatch.PointerPressed += (_, _) => Assign(hex);
            if (_settings.ObjectColorTags.TryGetValue(currentKey, out var current)
                && current.Equals(hex, StringComparison.OrdinalIgnoreCase))
            {
                swatch.BorderBrush = Palette.TextStrong;
            }

            swatchHost.Children.Add(swatch);
        }

        var propagate = new CheckBox
        {
            Content = "传播到同 schema 子对象",
            IsChecked = _settings.ColorPropagateToSchema,
            Margin = new Thickness(0, 2, 0, 6),
        };
        propagate.IsCheckedChanged += (_, _) => Persist(propagate, share: null);

        var share = new CheckBox
        {
            Content = "跨数据源共享同一对象名配色",
            IsChecked = _settings.ColorShareAcrossConnections,
            Margin = new Thickness(0, 2, 0, 6),
        };
        share.IsCheckedChanged += (_, _) => Persist(propagate, share);

        var clear = new Button { Content = "清除标记色", MinWidth = 96 };
        clear.Click += (_, _) => ClearTag();

        var close = new Button { Content = "关闭", IsCancel = true, MinWidth = 80 };
        close.Click += (_, _) => Close();

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 10, 0, 0),
            Children = { clear, close },
        };

        var root = new DockPanel { Margin = new Thickness(16, 14, 16, 16) };
        DockPanel.SetDock(actions, Dock.Bottom);
        root.Children.Add(actions);

        var body = new StackPanel
        {
            Children = { caption, swatchHost, propagate, share, _status },
        };
        root.Children.Add(body);
        Content = root;
    }

    /// <summary>打开标记色面板。</summary>
    public static ObjectColorTagPanel Show(Window? owner, ObjectRef reference, UiSettings settings, Action<UiSettings>? onChanged)
    {
        var panel = new ObjectColorTagPanel(owner, reference, settings, onChanged);
        if (owner is null)
        {
            panel.Show();
        }
        else
        {
            panel.Show(owner);
        }

        return panel;
    }

    /// <summary>自检用：当前对象落库的颜色值；未标记返回空串。</summary>
    internal string SelectedColorForTest =>
        _settings.ObjectColorTags.TryGetValue(ObjectTagKeys.ColorObject(_reference.Container, _reference.Name), out var hex)
            ? hex
            : string.Empty;

    private void Assign(string hex)
    {
        _settings.ObjectColorTags[ObjectTagKeys.ColorObject(_reference.Container, _reference.Name)] = hex;
        _settings.Save();
        _status.Text = "已标记 " + _reference.Name + " → " + hex;
        _onChanged?.Invoke(_settings);
    }

    private void ClearTag()
    {
        _settings.ObjectColorTags.Remove(ObjectTagKeys.ColorObject(_reference.Container, _reference.Name));
        _settings.Save();
        _status.Text = "已清除 " + _reference.Name + " 的标记色";
        _onChanged?.Invoke(_settings);
    }

    private void Persist(CheckBox propagate, CheckBox? share)
    {
        _settings.ColorPropagateToSchema = propagate.IsChecked == true;
        if (share is not null)
        {
            _settings.ColorShareAcrossConnections = share.IsChecked == true;
        }

        _settings.Save();
        _onChanged?.Invoke(_settings);
    }

    private static SolidColorBrush Brush(string hex) =>
        Color.TryParse(hex, out var color) ? new SolidColorBrush(color) : Palette.Faint;
}
