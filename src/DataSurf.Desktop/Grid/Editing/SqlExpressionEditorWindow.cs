using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace DataSurf.Desktop.Grid.Editing;

/// <summary>
/// 单元格 SQL 表达式编辑模式：选预置函数（当前时间 / 当前日期）或录入自定义表达式原文，
/// 确认后把 <see cref="SqlExpressionCellValue"/> 交回网格；不产生绑定参数，函数名提交时按方言解析。
/// </summary>
internal sealed class SqlExpressionEditorWindow : Window
{
    private static readonly (string Label, SqlExpressionKind Kind)[] Presets =
    [
        ("当前时间 NOW() / GETDATE()", SqlExpressionKind.Now),
        ("当前日期 CURRENT_DATE", SqlExpressionKind.CurrentDate),
        ("自定义表达式", SqlExpressionKind.Custom),
    ];

    private readonly ComboBox _preset;
    private readonly TextBox _custom;
    private readonly TextBlock _preview;
    private readonly TextBlock _error;

    private SqlExpressionEditorWindow(string column, string? existingRaw)
    {
        Title = "SQL 表达式 · " + column;
        Width = 460;
        Height = 320;
        Background = Palette.Background;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        _preset = new ComboBox
        {
            ItemsSource = Presets.Select(static entry => entry.Label).ToArray(),
            SelectedIndex = 0,
            Margin = new Thickness(0, 2, 0, 0),
        };
        _preset.SelectionChanged += (_, _) => SyncCustomEnabled();

        _custom = new TextBox
        {
            PlaceholderText = "例如 CURRENT_TIMESTAMP、UPPER(name)；只写 SET 右侧的表达式",
            IsEnabled = false,
            Margin = new Thickness(0, 2, 0, 0),
            FontFamily = new FontFamily("Cascadia Mono, Consolas, monospace"),
        };
        if (!string.IsNullOrWhiteSpace(existingRaw))
        {
            _custom.Text = existingRaw;
            _preset.SelectedIndex = 2;
        }

        _preview = new TextBlock
        {
            FontFamily = new FontFamily("Cascadia Mono, Consolas, monospace"),
            FontSize = 12,
            Foreground = Palette.Muted,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 8, 0, 0),
        };
        _error = new TextBlock { FontSize = 11, Foreground = Palette.Error, IsVisible = false };

        _custom.TextChanged += (_, _) => RefreshPreview();
        _preset.SelectionChanged += (_, _) => RefreshPreview();

        var rows = new StackPanel { Spacing = 8, Margin = new Thickness(16, 16, 16, 8) };
        rows.Children.Add(Row("预置", _preset));
        rows.Children.Add(Row("表达式", _custom));
        rows.Children.Add(_preview);
        rows.Children.Add(_error);

        var confirm = new Button { Content = "确定", MinWidth = 88, IsDefault = true };
        confirm.Click += (_, _) => Confirm();
        var cancel = new Button { Content = "取消", MinWidth = 80, IsCancel = true };
        cancel.Click += (_, _) => Close(null);
        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(16, 0, 16, 16),
            Children = { cancel, confirm },
        };

        var root = new DockPanel();
        DockPanel.SetDock(actions, Dock.Bottom);
        root.Children.Add(actions);
        root.Children.Add(rows);
        Content = root;

        RefreshPreview();
    }

    public static Task<SqlExpressionCellValue?> ShowAsync(Window owner, string column, string? existingRaw) =>
        new SqlExpressionEditorWindow(column, existingRaw).ShowDialog<SqlExpressionCellValue?>(owner);

    internal static SqlExpressionEditorWindow ForTest(string column) => new(column, null);

    internal string? PreviewForTest => _preview.Text;

    private void SyncCustomEnabled() => _custom.IsEnabled = SelectedKind == SqlExpressionKind.Custom;

    private SqlExpressionKind SelectedKind =>
        _preset.SelectedIndex >= 0 ? Presets[_preset.SelectedIndex].Kind : SqlExpressionKind.Now;

    private void Confirm()
    {
        var expression = Build();
        if (expression is null)
        {
            _error.IsVisible = true;
            _error.Text = "自定义表达式不能为空";
            return;
        }

        Close(expression);
    }

    private SqlExpressionCellValue? Build() => SelectedKind switch
    {
        SqlExpressionKind.Now => SqlExpressionCellValue.Now,
        SqlExpressionKind.CurrentDate => SqlExpressionCellValue.CurrentDate,
        _ => string.IsNullOrWhiteSpace(_custom.Text)
            ? null
            : SqlExpressionCellValue.Custom(_custom.Text.Trim()),
    };

    private void RefreshPreview()
    {
        var expression = Build();
        _preview.Text = expression is null
            ? "SET 子句：<待录入表达式>"
            : "SET 子句：" + expression.RawSql;
    }

    private static DockPanel Row(string label, Control control)
    {
        var text = new TextBlock
        {
            Text = label,
            FontSize = 12,
            Foreground = Palette.Muted,
            VerticalAlignment = VerticalAlignment.Center,
            Width = 72,
        };
        var row = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(text, Dock.Left);
        row.Children.Add(text);
        row.Children.Add(control);
        return row;
    }
}
