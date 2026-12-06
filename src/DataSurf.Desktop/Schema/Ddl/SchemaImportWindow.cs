using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Abstractions;
using DataSurf.Core.Schema;

namespace DataSurf.Desktop.Schema.Ddl;

/// <summary>
/// 结构导入向导：粘贴 DDL 脚本，先切分预览要执行的语句，确认后逐条在当前会话上建对象；
/// 单条失败记入结果清单并继续后续语句。执行完成后回调外壳刷新结构树。
/// </summary>
internal sealed class SchemaImportWindow : Window
{
    private readonly IDbSession? _session;
    private readonly Action _onImported;
    private readonly TextBox _script = new();
    private readonly ListBox _plan = new();
    private readonly TextBlock _status = new();
    private readonly Button _run = new();
    private ImportPlan _current = new(Array.Empty<ImportStatement>());
    private bool _closed;

    private SchemaImportWindow(IDbSession? session, Action onImported)
    {
        _session = session;
        _onImported = onImported;

        Title = "导入 DDL 脚本建对象";
        Width = 720;
        Height = 520;
        MinWidth = 520;
        MinHeight = 380;
        Background = Palette.Surface;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        BuildLayout();
        RebuildPlan();
        Closed += (_, _) => _closed = true;
    }

    /// <summary>打开导入向导窗口。</summary>
    public static SchemaImportWindow Show(Window owner, IDbSession? session, Action onImported)
    {
        var window = new SchemaImportWindow(session, onImported);
        window.Show(owner);
        return window;
    }

    internal static SchemaImportWindow ForTest(IDbSession? session, Action onImported) =>
        new(session, onImported);

    /// <summary>预览到的待执行语句条数。</summary>
    internal int PlanCountForTest => _current.Count;

    internal string LastStatusForTest => _status.Text ?? string.Empty;

    internal bool IsClosedForTest => _closed;

    /// <summary>自检写入脚本并刷新预览。</summary>
    internal void SetScriptForTest(string script)
    {
        _script.Text = script;
        RebuildPlan();
    }

    /// <summary>自检直接跑执行流程，返回状态行摘要。</summary>
    internal async Task<string> ExecuteForTestAsync()
    {
        await ExecuteAsync();
        return _status.Text ?? string.Empty;
    }

    private void BuildLayout()
    {
        _script.AcceptsReturn = true;
        _script.PlaceholderText = "粘贴建表 / 视图 / 例程 DDL 脚本；语句以分号分隔";
        _script.FontFamily = Palette.MonoFont;
        _script.FontSize = 12;
        _script.AcceptsReturn = true;
        _script.TextChanged += (_, _) => RebuildPlan();
        DockPanel.SetDock(_script, Dock.Top);

        _plan.Background = Brushes.Transparent;
        _plan.SelectionMode = SelectionMode.Single;

        _run.Content = "预览无误后执行导入";
        _run.MinHeight = 30;
        _run.Margin = new Thickness(12, 6, 12, 6);
        _run.Click += (_, _) => _ = ExecuteAsync();

        _status.Foreground = Palette.Muted;
        _status.FontSize = 11;
        _status.Margin = new Thickness(12, 4, 12, 10);

        var scriptBox = new Border
        {
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Margin = new Thickness(12, 12, 12, 6),
            Child = _script,
        };

        var planLabel = new TextBlock
        {
            Text = "待执行语句预览",
            FontSize = 12,
            Foreground = Palette.Muted,
            Margin = new Thickness(12, 6, 12, 2),
        };

        var root = new DockPanel();
        DockPanel.SetDock(scriptBox, Dock.Top);
        DockPanel.SetDock(planLabel, Dock.Top);
        DockPanel.SetDock(_run, Dock.Bottom);
        DockPanel.SetDock(_status, Dock.Bottom);
        root.Children.Add(scriptBox);
        root.Children.Add(planLabel);
        root.Children.Add(_run);
        root.Children.Add(_status);
        root.Children.Add(_plan);
        Content = root;
    }

    private void RebuildPlan()
    {
        _current = ScriptImport.Plan(_script.Text ?? string.Empty);
        _plan.ItemsSource = _current.Statements.Select(BuildPlanRow).ToArray();
        _status.Text = _current.Count == 0
            ? "没有可执行的语句"
            : "待执行 " + _current.Count + " 条语句；确认预览后再执行";
    }

    private async Task ExecuteAsync()
    {
        if (_session is null)
        {
            _status.Text = "尚未连接数据源，不能执行导入";
            return;
        }

        if (_current.Count == 0)
        {
            _status.Text = "脚本为空，没有可执行的语句";
            return;
        }

        _run.IsEnabled = false;
        try
        {
            var outcome = await ScriptImport.ExecuteAsync(_session, _current, CancellationToken.None);
            if (outcome.AllSucceeded)
            {
                _status.Text = "导入完成：" + outcome.Succeeded + " / " + outcome.Executed + " 条语句成功";
                _onImported();
            }
            else
            {
                _status.Text = "导入结束：成功 " + outcome.Succeeded + " / " + outcome.Executed
                    + "；失败 " + outcome.Errors.Count + " 条";
            }
        }
        finally
        {
            _run.IsEnabled = true;
        }
    }

    private static Control BuildPlanRow(ImportStatement statement)
    {
        var index = new TextBlock
        {
            Text = "#" + statement.Index,
            FontSize = 11,
            Foreground = Palette.Faint,
            Width = 36,
            VerticalAlignment = VerticalAlignment.Top,
        };

        var text = new TextBlock
        {
            Text = statement.Text,
            FontSize = 12,
            Foreground = Palette.Code,
            FontFamily = Palette.MonoFont,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
        };

        return new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            Margin = new Thickness(8, 3),
            Children = { index, text },
        };
    }
}
