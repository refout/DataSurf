using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using DataSurf.Core.Schema;

namespace DataSurf.Desktop.Schema.Windows;

/// <summary>
/// 「SQL 解析作用域」页：当前文件作用域开关 + 数据源级 schema 搜索路径清单。
/// 改动落在 <see cref="ResolutionScope"/> 模型上，保存后补全 / 解析按启用路径过滤候选。
/// </summary>
internal sealed class SqlResolutionWindow : Window
{
    private readonly ResolutionScope _scope;
    private readonly Action<ResolutionScope> _onSave;
    private readonly CheckBox _fileScope = new();
    private readonly ListBox _paths = new();
    private readonly TextBlock _status = new();

    private SqlResolutionWindow(ResolutionScope scope, Action<ResolutionScope> onSave)
    {
        _scope = scope;
        _onSave = onSave;

        Title = "SQL 解析作用域";
        Width = 620;
        Height = 460;
        MinWidth = 480;
        MinHeight = 340;
        Background = Palette.Surface;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        BuildLayout();
        RefreshPaths();
    }

    /// <summary>打开作用域页。</summary>
    public static SqlResolutionWindow Show(Window owner, ResolutionScope scope, Action<ResolutionScope> onSave)
    {
        var window = new SqlResolutionWindow(scope, onSave);
        window.Show(owner);
        return window;
    }

    internal static SqlResolutionWindow ForTest(ResolutionScope scope, Action<ResolutionScope> onSave) =>
        new(scope, onSave);

    internal ResolutionScope ScopeForTest => _scope;

    internal string LastStatusForTest => _status.Text ?? string.Empty;

    /// <summary>自检切换文件作用域开关。</summary>
    internal void SetFileScopeForTest(bool enabled)
    {
        _fileScope.IsChecked = enabled;
        _scope.UseFileScope = enabled;
    }

    /// <summary>自检切换某条 schema 路径开关。</summary>
    internal void TogglePathForTest(string schema)
    {
        _scope.Toggle(schema);
        RefreshPaths();
    }

    /// <summary>自检触发保存回调。</summary>
    internal void SaveForTest() => SaveScope();

    private void BuildLayout()
    {
        _fileScope.Content = "把当前文件里出现过的对象纳入补全 / 解析";
        _fileScope.FontSize = 13;
        _fileScope.Foreground = Palette.Text;
        _fileScope.Margin = new Thickness(12, 12, 12, 6);
        _fileScope.IsChecked = _scope.UseFileScope;
        _fileScope.IsCheckedChanged += (_, _) => _scope.UseFileScope = _fileScope.IsChecked == true;

        var pathsLabel = new TextBlock
        {
            Text = "数据源级 schema 搜索路径（关闭后不参与补全 / 解析）",
            FontSize = 12,
            Foreground = Palette.Muted,
            Margin = new Thickness(12, 6, 12, 2),
        };

        _paths.Background = Brushes.Transparent;

        var save = new Button
        {
            Content = "保存作用域设置",
            MinHeight = 30,
            Margin = new Thickness(12, 6, 12, 6),
        };
        save.Click += (_, _) => SaveScope();

        _status.Foreground = Palette.Muted;
        _status.FontSize = 11;
        _status.Margin = new Thickness(12, 4, 12, 10);

        var root = new DockPanel();
        DockPanel.SetDock(_fileScope, Dock.Top);
        DockPanel.SetDock(pathsLabel, Dock.Top);
        DockPanel.SetDock(save, Dock.Bottom);
        DockPanel.SetDock(_status, Dock.Bottom);
        root.Children.Add(_fileScope);
        root.Children.Add(pathsLabel);
        root.Children.Add(save);
        root.Children.Add(_status);
        root.Children.Add(_paths);
        Content = root;
    }

    private void RefreshPaths()
    {
        _paths.ItemsSource = _scope.Paths.Select(BuildPathRow).ToArray();
    }

    private Control BuildPathRow(ScopePathEntry entry)
    {
        var box = new CheckBox
        {
            Content = entry.Schema,
            IsChecked = entry.Enabled,
            FontSize = 13,
            Foreground = Palette.Text,
            Margin = new Thickness(8, 3),
        };
        box.IsCheckedChanged += (_, _) =>
        {
            _scope.Toggle(entry.Schema);
            RefreshPaths();
        };
        return box;
    }

    private void SaveScope()
    {
        _onSave(_scope);
        var enabled = _scope.Paths.Count(static p => p.Enabled);
        _status.Text = "已保存：文件作用域 " + (_scope.UseFileScope ? "开" : "关")
            + "，启用路径 " + enabled + " / " + _scope.Paths.Count + " 条";
    }
}
