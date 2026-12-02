using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using AvaloniaEdit;
using AvaloniaEdit.CodeCompletion;
using AvaloniaGrid = Avalonia.Controls.Grid;
using DataSurf.Abstractions;
using DataSurf.Core;
using DataSurf.Editor;
using DataSurf.Sql.Structure;

namespace DataSurf.Desktop;

/// <summary>
/// 主窗口：左边结构树，中间编辑器，下边结果网格，底下状态栏。
/// 只有一个连接、一份文档，先把“连上—写 SQL—跑—看结果—改错”这条闭环走通。
/// </summary>
internal sealed class ShellWindow : Window
{
    private readonly SessionHost _host;
    private readonly IReadOnlyList<ProviderDescriptor> _providers;
    private readonly ExecutionPipeline _pipeline = new();
    private readonly SqlLineColorizer _colorizer = new();
    private readonly ResultGridView _grid = new();
    private readonly TextEditor _editor = new();
    private readonly TextBlock _status = new();
    private readonly TextBlock _connectionLabel = new();
    private readonly TextBlock _resultSummary = new();
    private readonly CheckBox _readOnly = new() { Content = "只读", VerticalAlignment = VerticalAlignment.Center };
    private readonly SchemaTree _tree;

    private IDbSession? _session;
    private SchemaSnapshot _schema = SchemaSnapshot.Empty;
    private CancellationTokenSource? _execution;
    private bool _busy;

    public ShellWindow(SessionHost host)
    {
        _host = host;
        _providers = host.Providers;
        _tree = new SchemaTree(message => SetStatus(message), OpenTable);

        Title = "DataSurf";
        Width = 1360;
        Height = 860;
        MinWidth = 960;
        MinHeight = 600;
        Background = Palette.Background;

        Content = BuildLayout();
        _colorizer.Refresh(string.Empty);
        _editor.TextArea.TextView.LineTransformers.Add(_colorizer);
        _editor.Text = "-- Ctrl+Space 补全，F5 执行光标所在语句\nselect ";

        AddHandler(KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
        Opened += async (_, _) => await AutoConnectAsync();
        Closing += (_, _) => _execution?.Cancel();
    }

    private Control BuildLayout()
    {
        var root = new DockPanel();

        var header = BuildHeader();
        DockPanel.SetDock(header, Dock.Top);
        root.Children.Add(header);

        var statusBar = BuildStatusBar();
        DockPanel.SetDock(statusBar, Dock.Bottom);
        root.Children.Add(statusBar);

        var left = BuildLeftPanel();
        DockPanel.SetDock(left, Dock.Left);
        root.Children.Add(left);

        root.Children.Add(BuildWorkArea());
        return root;
    }

    private Control BuildHeader()
    {
        var bar = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            Margin = new Thickness(12, 8, 12, 8),
            VerticalAlignment = VerticalAlignment.Center
        };

        bar.Children.Add(new TextBlock
        {
            Text = "DataSurf",
            FontSize = 13,
            FontWeight = FontWeight.SemiBold,
            Foreground = Palette.Text,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 10, 0)
        });

        bar.Children.Add(ToolbarButton("连接", async () => await ShowConnectAsync()));
        bar.Children.Add(ToolbarButton("断开", async () => await DisconnectAsync()));
        bar.Children.Add(_readOnly);
        bar.Children.Add(Separator());
        bar.Children.Add(ToolbarButton("执行 (F5)", async () => await ExecuteAsync()));
        bar.Children.Add(ToolbarButton("检查", () =>
        {
            CheckNow();
            return Task.CompletedTask;
        }));
        bar.Children.Add(ToolbarButton("补全", async () => await CompleteAsync()));
        bar.Children.Add(Separator());

        _connectionLabel.Text = "未连接";
        _connectionLabel.FontSize = 12;
        _connectionLabel.Foreground = Palette.Muted;
        _connectionLabel.VerticalAlignment = VerticalAlignment.Center;
        bar.Children.Add(_connectionLabel);

        return new Border
        {
            Background = Palette.SurfaceAlt,
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Child = bar
        };
    }

    private Control BuildStatusBar()
    {
        _status.Text = "就绪";
        _status.FontSize = 12;
        _status.Foreground = Palette.Muted;
        _status.VerticalAlignment = VerticalAlignment.Center;
        _status.TextTrimming = TextTrimming.CharacterEllipsis;

        return new Border
        {
            Background = Palette.SurfaceAlt,
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(12, 5, 12, 5),
            Child = _status
        };
    }

    private Control BuildLeftPanel()
    {
        var panel = new DockPanel { Width = 300 };

        var title = new TextBlock
        {
            Text = "数据库资源管理器",
            FontSize = 12,
            Foreground = Palette.Muted,
            Margin = new Thickness(12, 10, 12, 6)
        };
        DockPanel.SetDock(title, Dock.Top);
        panel.Children.Add(title);

        var scroll = new ScrollViewer { Content = _tree.View };
        panel.Children.Add(scroll);

        return new Border
        {
            Background = Palette.Surface,
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(0, 0, 1, 0),
            Child = panel
        };
    }

    private Control BuildWorkArea()
    {
        _editor.FontFamily = FontFamily.Parse(Palette.MonoFont);
        _editor.FontSize = 13;
        _editor.ShowLineNumbers = true;
        _editor.Background = Palette.Background;
        _editor.Padding = new Thickness(8, 8, 0, 8);
        _editor.TextChanged += (_, _) =>
        {
            _colorizer.Refresh(_editor.Text ?? string.Empty);
            _editor.TextArea.TextView.InvalidateVisual();
            SetStatus(string.Empty);
        };

        var editorBorder = new Border
        {
            Background = Palette.Background,
            Padding = new Thickness(4),
            Child = _editor
        };

        var resultHeader = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 12,
            Margin = new Thickness(12, 6, 12, 6),
            Children =
            {
                new TextBlock { Text = "数据库输出", FontSize = 12, Foreground = Palette.Muted },
                _resultSummary
            }
        };
        _resultSummary.FontSize = 12;
        _resultSummary.Foreground = Palette.Muted;

        var resultPanel = new DockPanel
        {
            Background = Palette.Background,
            Children = { resultHeader, _grid }
        };
        DockPanel.SetDock(resultHeader, Dock.Top);

        var splitter = new GridSplitter
        {
            Height = 4,
            Background = Palette.Border,
            ResizeDirection = GridResizeDirection.Rows,
            HorizontalAlignment = HorizontalAlignment.Stretch
        };

        var grid = new AvaloniaGrid
        {
            RowDefinitions = new RowDefinitions("*,4,320"),
            Children = { editorBorder, splitter, resultPanel }
        };
        AvaloniaGrid.SetRow(editorBorder, 0);
        AvaloniaGrid.SetRow(splitter, 1);
        AvaloniaGrid.SetRow(resultPanel, 2);

        return grid;
    }

    private static Button ToolbarButton(string text, Func<Task> onClick)
    {
        var button = new Button { Content = text, FontSize = 12, Padding = new Thickness(10, 4), MinHeight = 26 };
        button.Click += async (_, _) => await onClick();
        return button;
    }

    private static Control Separator() => new Border
    {
        Width = 1,
        Height = 18,
        Margin = new Thickness(6, 0),
        Background = Palette.Border,
        VerticalAlignment = VerticalAlignment.Center
    };

    private async Task AutoConnectAsync()
    {
        var connection = Environment.GetEnvironmentVariable("DS_CONN");
        if (string.IsNullOrWhiteSpace(connection))
        {
            SetStatus("未自动连接：点“连接”选择数据源，或设置 DS_CONN 环境变量");
            return;
        }

        var provider = Environment.GetEnvironmentVariable("DS_PROVIDER") ?? "postgres";
        await ConnectAsync(new ConnectionProfile(provider, "默认连接", connection, _readOnly.IsChecked == true));
    }

    private async Task ShowConnectAsync()
    {
        var profile = await ConnectDialog.ShowAsync(this, _providers, "postgres");
        if (profile is null)
        {
            return;
        }

        await ConnectAsync(profile with { ReadOnly = _readOnly.IsChecked == true });
    }

    private async Task ConnectAsync(ConnectionProfile profile)
    {
        await DisconnectAsync();
        SetStatus("连接中：" + profile.Name);

        try
        {
            _session = await _host.OpenAsync(profile, CancellationToken.None);
        }
        catch (ProviderException ex)
        {
            SetStatus("连接失败：" + ex.Message, error: true);
            return;
        }
        catch (Exception ex)
        {
            SetStatus("连接失败：" + ex.GetType().Name + "：" + ex.Message, error: true);
            return;
        }

        var descriptor = _session.Descriptor;
        _connectionLabel.Text = descriptor.DisplayName + " · " + profile.Name + (_session.ReadOnly ? " · 只读" : string.Empty);

        await _tree.LoadAsync(_session, profile.Name);
        SetStatus("已连接，正在载入元数据…");

        var session = _session;
        var snapshot = await SchemaSnapshot.LoadAsync(session, await PickContainerAsync(session), 500, CancellationToken.None);
        _schema = snapshot;
        SetStatus(
            "已连接 · " + snapshot.TableCount + " 张表 / " + snapshot.ColumnCount + " 列 · 元数据 "
            + snapshot.LoadedIn.TotalMilliseconds.ToString("F0") + " ms");
    }

    /// <summary>
    /// M1 只取一个容器做元数据快照：优先 public，其次第一个非系统 schema。
    /// PG 的容器列表里混着 pg_toast_temp_* 这类临时 schema，直接取第一个会拿到空的。
    /// </summary>
    private static async Task<string> PickContainerAsync(IDbSession session)
    {
        var containers = await session.GetContainersAsync(CancellationToken.None);
        if (containers.Count == 0)
        {
            return string.Empty;
        }

        var preferred = containers.FirstOrDefault(static c => c.Name.Equals("public", StringComparison.OrdinalIgnoreCase));
        if (preferred is not null)
        {
            return preferred.Name;
        }

        var usable = containers.FirstOrDefault(static c =>
            !c.Name.StartsWith("pg_", StringComparison.OrdinalIgnoreCase)
            && !c.Name.Equals("information_schema", StringComparison.OrdinalIgnoreCase));

        return (usable ?? containers[0]).Name;
    }

    private async Task DisconnectAsync()
    {
        if (_session is null)
        {
            return;
        }

        try
        {
            await _session.DisposeAsync();
        }
        catch
        {
            // 关闭失败不阻断后续重连
        }

        _session = null;
        _schema = SchemaSnapshot.Empty;
        _grid.SetResult(null);
        _resultSummary.Text = string.Empty;
        _connectionLabel.Text = "未连接";
        _tree.View.Items.Clear();
    }

    private async Task ExecuteAsync()
    {
        if (_session is null)
        {
            SetStatus("先连接一个数据源", error: true);
            return;
        }

        if (_busy)
        {
            _execution?.Cancel();
            return;
        }

        _busy = true;
        _execution = new CancellationTokenSource();
        var token = _execution.Token;
        SetStatus("执行中…");

        try
        {
            var selection = _editor.TextArea.Selection;
            var outcome = selection.IsEmpty
                ? await _pipeline.RunAtCaretAsync(_session, _editor.Text ?? string.Empty, _editor.TextArea.Caret.Offset, token)
                : await _pipeline.RunAsync(_session, selection.GetText(), token);

            _grid.SetResult(outcome.Result);
            _resultSummary.Text = outcome.Result.Columns.Count > 0
                ? outcome.Result.Rows.Count + " 行 · " + outcome.Result.Columns.Count + " 列 · "
                  + outcome.Result.Elapsed.TotalMilliseconds.ToString("F1") + " ms"
                : "影响 " + outcome.Result.AffectedRows + " 行 · "
                  + outcome.Result.Elapsed.TotalMilliseconds.ToString("F1") + " ms";

            SetStatus("执行完成 · " + outcome.Result.Elapsed.TotalMilliseconds.ToString("F1") + " ms");
        }
        catch (OperationCanceledException)
        {
            SetStatus("已取消");
        }
        catch (ProviderException ex)
        {
            _grid.SetResult(null);
            _resultSummary.Text = string.Empty;
            SetStatus(ex.Message, error: true);
        }
        catch (Exception ex)
        {
            _grid.SetResult(null);
            SetStatus(ex.GetType().Name + "：" + ex.Message, error: true);
        }
        finally
        {
            _busy = false;
            _execution?.Dispose();
            _execution = null;
        }
    }

    private void CheckNow()
    {
        var diagnostics = SqlDiagnostics.Run(_editor.Text ?? string.Empty, _schema.Tables);
        _colorizer.SetDiagnostics(diagnostics);
        _editor.TextArea.TextView.InvalidateVisual();

        if (_schema.TableCount == 0)
        {
            SetStatus("还没有元数据可比对，先连接数据源", error: true);
            return;
        }

        SetStatus(
            diagnostics.Count == 0
                ? "检查完成：没发现问题"
                : "检查完成：" + diagnostics.Count + " 处 · " + string.Join("；", diagnostics.Take(3).Select(static d => d.Word + " → " + d.Message)),
            error: diagnostics.Count > 0);
    }

    private async Task CompleteAsync()
    {
        if (_session is null)
        {
            SetStatus("先连接一个数据源", error: true);
            return;
        }

        var text = _editor.Text ?? string.Empty;
        var caret = _editor.TextArea.Caret.Offset;
        var items = await new SqlCompletionProvider(_schema.Tables)
            .GetAsync(new CompletionRequest(text, caret, null, null), CancellationToken.None);

        if (items.Count == 0)
        {
            SetStatus("没有匹配的候选");
            return;
        }

        var window = new CompletionWindow(_editor.TextArea);
        foreach (var item in items)
        {
            window.CompletionList.CompletionData.Add(new SqlCompletionData(item));
        }

        window.StartOffset = caret - PrefixLength(text, caret);
        window.EndOffset = caret;
        window.Show();
    }

    private static int PrefixLength(string text, int caret)
    {
        var start = caret;
        while (start > 0 && (char.IsLetterOrDigit(text[start - 1]) || text[start - 1] is '_' or '$'))
        {
            start--;
        }

        return caret - start;
    }

    private void OpenTable(string container, string table)
    {
        var prefix = string.IsNullOrEmpty(container) ? table : container + "." + table;
        _editor.Text = "select * from " + prefix + " limit 100;";
        _editor.TextArea.Caret.Offset = _editor.Text.Length;
        _editor.Focus();
        SetStatus("已生成查询 · " + prefix);
    }

    internal void SetSql(string sql)
    {
        _editor.Text = sql;
        _editor.TextArea.Caret.Offset = sql.Length;
    }

    internal void CheckVisible() => CheckNow();

    internal Task RunVisibleAsync() => ExecuteAsync();

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.F5)
        {
            e.Handled = true;
            _ = ExecuteAsync();
            return;
        }

        if (e.Key == Key.Enter && e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            e.Handled = true;
            _ = ExecuteAsync();
            return;
        }

        if (e.Key == Key.Space && e.KeyModifiers == KeyModifiers.Control)
        {
            e.Handled = true;
            _ = CompleteAsync();
        }
    }

    private void SetStatus(string message, bool error = false)
    {
        _status.Text = message;
        _status.Foreground = error ? Palette.Error : Palette.Muted;
    }
}
