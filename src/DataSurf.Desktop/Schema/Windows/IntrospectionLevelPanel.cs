using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using DataSurf.Core;

namespace DataSurf.Desktop.Schema.Windows;

/// <summary>级别选项：枚举、展示文案与图标态成对。</summary>
internal sealed record LevelOption(IntrospectionLevel Level, string Label, bool Inherited = false);

/// <summary>
/// 内省级别面板：选择自动 / 继承 / 级别 1–3，并触发模型强制加载或遗忘。
/// 级别只影响下一次取数范围；切换本身不改数据库。
/// </summary>
internal sealed partial class IntrospectionLevelPanel : Window
{
    private readonly ListBox _levels = new();
    private readonly Button _forceLoad = new() { Content = "强制加载模型", MinWidth = 120 };
    private readonly Button _forget = new() { Content = "遗忘模型", MinWidth = 120 };

    /// <summary>选中级别变化时回调，由外壳回写当前级别。</summary>
    public event Action<IntrospectionLevel>? LevelSelected;

    /// <summary>请求按当前级别重新抓取模型。</summary>
    public event Action? ForceLoadRequested;

    /// <summary>请求清空内存模型。</summary>
    public event Action? ForgetRequested;

    private IntrospectionLevel _current;

    private static readonly LevelOption[] Options =
    {
        new(IntrospectionLevel.Auto, ModelLifecycleCommands.Describe(IntrospectionLevel.Auto)),
        new(IntrospectionLevel.Inherited, ModelLifecycleCommands.Describe(IntrospectionLevel.Inherited), Inherited: true),
        new(IntrospectionLevel.Level1, ModelLifecycleCommands.Describe(IntrospectionLevel.Level1)),
        new(IntrospectionLevel.Level2, ModelLifecycleCommands.Describe(IntrospectionLevel.Level2)),
        new(IntrospectionLevel.Level3, ModelLifecycleCommands.Describe(IntrospectionLevel.Level3)),
    };

    private IntrospectionLevelPanel(IntrospectionLevel current)
    {
        _current = current;
        Title = "内省级别与模型";
        Width = 420;
        Height = 420;
        MinWidth = 340;
        MinHeight = 320;
        Background = Palette.Background;

        _levels.ItemTemplate = new FuncDataTemplate<LevelOption>((option, _) =>
        {
            var row = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 8,
                VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
            };
            row.Children.Add(DgIcons.Level(option.Level, option.Inherited));
            row.Children.Add(new TextBlock
            {
                Text = option.Label,
                VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
            });
            return row;
        });

        _levels.ItemsSource = Options;
        _levels.SelectedItem = Options.First(option => option.Level == current);
        _levels.SelectionChanged += (_, _) =>
        {
            if (_levels.SelectedItem is LevelOption option)
            {
                _current = option.Level;
                LevelSelected?.Invoke(option.Level);
            }
        };

        _forceLoad.Click += (_, _) => ForceLoadRequested?.Invoke();
        _forget.Click += (_, _) => ForgetRequested?.Invoke();

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Margin = new Thickness(10, 8, 10, 10),
            Children = { _forceLoad, _forget },
        };

        var body = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(buttons, Dock.Bottom);
        body.Children.Add(_levels);
        body.Children.Add(buttons);
        Content = body;
    }

    /// <summary>打开面板并回显当前级别。</summary>
    public static IntrospectionLevelPanel ShowFor(Window? owner, IntrospectionLevel current)
    {
        var panel = new IntrospectionLevelPanel(current);
        if (owner is not null)
        {
            panel.Show(owner);
        }
        else
        {
            panel.Show();
        }

        return panel;
    }

}
