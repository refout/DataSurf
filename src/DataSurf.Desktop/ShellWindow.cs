using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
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
/// 检查与补全都不设按钮——打字就自动检查，输入字母或点号就自动弹候选。
/// </summary>
internal sealed class ShellWindow : Window
{
    private readonly SessionHost _host;
    private readonly IReadOnlyList<ProviderDescriptor> _providers;
    private readonly ExecutionPipeline _pipeline = new();
    private readonly SqlLineColorizer _colorizer = new();
    private readonly SqlDiagnosticOverlay _overlay;
    private readonly ResultGridView _grid = new();
    private readonly TextEditor _editor = new();
    private readonly TextBlock _status = new();
    private readonly TextBlock _connectionLabel = new();
    private readonly TextBlock _infoLabel = new();
    private readonly TextBlock _resultSummary = new();
    private readonly TextBlock _resultFlags = new();
    private readonly TextBlock _breadcrumb = new();
    private readonly TextBlock _tabTitle = new();
    private readonly CheckBox _readOnly = new() { Content = "只读", FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
    private readonly SchemaTree _tree;
    private readonly DispatcherTimer _checkTimer;

    private IDbSession? _session;
    private SchemaSnapshot _schema = SchemaSnapshot.Empty;
    private CancellationTokenSource? _execution;
    private CompletionWindow? _completion;
    private bool _busy;
    private bool _suppressAutoComplete;

    public ShellWindow(SessionHost host)
    {
        _host = host;
        _providers = host.Providers;
        _tree = new SchemaTree(message => SetStatus(message), OpenTable);

        Title = "DataSurf";
        Width = 1440;
        Height = 900;
        MinWidth = 1000;
        MinHeight = 620;
        Background = Palette.Background;

        _checkTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        _checkTimer.Tick += (_, _) =>
        {
            _checkTimer.Stop();
            RunDiagnostics(silent: true);
        };

        Content = BuildLayout();

        _colorizer.Refresh(string.Empty);
        _editor.TextArea.TextView.LineTransformers.Add(_colorizer);
        _overlay = new SqlDiagnosticOverlay(_editor);
        _editor.TextArea.TextEntered += OnTextEntered;
        _editor.Text = "select id, name, status, is_active, created_at from users order by id;";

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
        var stack = new StackPanel();

        // 顶端标签条：一眼看出当前会话连的是谁
        var tabStrip = new DockPanel
        {
            Background = Palette.Background,
            Height = 34
        };

        var tab = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(12, 0, 0, 0),
            Children =
            {
                new TextBlock
                {
                    Text = "●",
                    FontSize = 10,
                    Foreground = Palette.Success,
                    VerticalAlignment = VerticalAlignment.Center
                },
                _tabTitle,
                new TextBlock
                {
                    Text = "console",
                    FontSize = 12,
                    Foreground = Palette.Text,
                    VerticalAlignment = VerticalAlignment.Center
                },
                new TextBlock
                {
                    Text = "×",
                    FontSize = 13,
                    Foreground = Palette.Faint,
                    Margin = new Thickness(4, 0, 0, 0),
                    VerticalAlignment = VerticalAlignment.Center
                }
            }
        };

        _tabTitle.Text = "DataSurf";
        _tabTitle.FontSize = 11;
        _tabTitle.Foreground = Palette.Muted;
        _tabTitle.VerticalAlignment = VerticalAlignment.Center;

        tabStrip.Children.Add(tab);
        stack.Children.Add(tabStrip);

        // 工具条：只留真正需要点的动作，检查与补全已经在输入时自动发生
        var toolbarLeft = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            VerticalAlignment = VerticalAlignment.Center
        };

        toolbarLeft.Children.Add(PrimaryButton("执行 (F5)", async () => await ExecuteAsync()));
        toolbarLeft.Children.Add(Separator());
        toolbarLeft.Children.Add(ToolbarButton("连接", async () => await ShowConnectAsync()));
        toolbarLeft.Children.Add(ToolbarButton("断开", async () => await DisconnectAsync()));
        toolbarLeft.Children.Add(_readOnly);
        toolbarLeft.Children.Add(Separator());
        toolbarLeft.Children.Add(ToolbarButton("取消", () =>
        {
            _execution?.Cancel();
            return Task.CompletedTask;
        }));

        _connectionLabel.Text = "未连接";
        _connectionLabel.FontSize = 11;
        _connectionLabel.Foreground = Palette.Muted;
        _connectionLabel.VerticalAlignment = VerticalAlignment.Center;
        _connectionLabel.Margin = new Thickness(0, 0, 12, 0);

        var toolbar = new DockPanel
        {
            Background = Palette.Toolbar,
            Height = 40,
            Margin = new Thickness(8, 0, 8, 0)
        };

        DockPanel.SetDock(_connectionLabel, Dock.Right);
        toolbar.Children.Add(_connectionLabel);
        toolbar.Children.Add(toolbarLeft);

        stack.Children.Add(new Border
        {
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(0, 1, 0, 1),
            Child = toolbar
        });

        return stack;
    }

    private Control BuildStatusBar()
    {
        _status.Text = "就绪";
        _status.FontSize = 11;
        _status.Foreground = Palette.Muted;
        _status.VerticalAlignment = VerticalAlignment.Center;
        _status.TextTrimming = TextTrimming.CharacterEllipsis;

        _infoLabel.Text = string.Empty;
        _infoLabel.FontSize = 11;
        _infoLabel.Foreground = Palette.Faint;
        _infoLabel.VerticalAlignment = VerticalAlignment.Center;

        var bar = new DockPanel { Margin = new Thickness(12, 0, 12, 0) };
        DockPanel.SetDock(_infoLabel, Dock.Right);
        bar.Children.Add(_infoLabel);
        bar.Children.Add(_status);

        return new Border
        {
            Background = Palette.SurfaceAlt,
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(0, 1, 0, 0),
            Height = 26,
            Child = bar
        };
    }

    private Control BuildLeftPanel()
    {
        var panel = new DockPanel { Width = 300 };

        var header = new DockPanel { Margin = new Thickness(12, 9, 8, 6) };
        var title = new TextBlock
        {
            Text = "数据库资源管理器",
            FontSize = 11,
            FontWeight = FontWeight.SemiBold,
            Foreground = Palette.Muted,
            VerticalAlignment = VerticalAlignment.Center
        };
        header.Children.Add(title);

        var refresh = new Button
        {
            Content = "⟳",
            FontSize = 12,
            Padding = new Thickness(4, 0),
            MinHeight = 20,
            Background = Brushes.Transparent,
            HorizontalAlignment = HorizontalAlignment.Right
        };
        refresh.Click += async (_, _) =>
        {
            if (_session is not null)
            {
                await _tree.LoadAsync(_session, "默认连接");
            }
        };
        DockPanel.SetDock(refresh, Dock.Right);
        header.Children.Add(refresh);

        DockPanel.SetDock(header, Dock.Top);
        panel.Children.Add(header);

        var scroll = new ScrollViewer { Content = _tree.View, Padding = new Thickness(0, 0, 0, 8) };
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
        _editor.Padding = new Thickness(6, 6, 0, 6);
        _editor.TextChanged += (_, _) =>
        {
            _colorizer.Refresh(_editor.Text ?? string.Empty);
            _editor.TextArea.TextView.InvalidateVisual();

            // 文本一变，旧诊断立即作废；随即排一次新的检查
            _checkTimer.Stop();
            if (_schema.TableCount > 0)
            {
                _checkTimer.Start();
            }
        };

        _breadcrumb.Text = "datasurf_probe / public";
        _breadcrumb.FontSize = 11;
        _breadcrumb.Foreground = Palette.Faint;
        _breadcrumb.Margin = new Thickness(10, 4, 10, 4);

        var breadcrumb = new Border
        {
            Background = Palette.SurfaceAlt,
            BorderBrush = Palette.BorderSoft,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Child = _breadcrumb
        };

        var editorArea = new DockPanel();
        DockPanel.SetDock(breadcrumb, Dock.Top);
        editorArea.Children.Add(breadcrumb);
        editorArea.Children.Add(_editor);

        var resultHeader = new DockPanel { Margin = new Thickness(10, 2, 12, 2), Height = 30 };
        var resultLeft = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 10,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new TextBlock { Text = "数据库输出", FontSize = 11, Foreground = Palette.Muted, VerticalAlignment = VerticalAlignment.Center },
                _resultSummary,
                _resultFlags
            }
        };

        _resultSummary.FontFamily = FontFamily.Parse(Palette.MonoFont);
        _resultSummary.FontSize = 11;
        _resultSummary.Foreground = Palette.Muted;
        _resultSummary.VerticalAlignment = VerticalAlignment.Center;

        _resultFlags.FontSize = 11;
        _resultFlags.Foreground = Palette.Warning;
        _resultFlags.VerticalAlignment = VerticalAlignment.Center;

        resultHeader.Children.Add(resultLeft);

        var resultPanel = new DockPanel
        {
            Background = Palette.Background,
            Children = { resultHeader, _grid }
        };
        DockPanel.SetDock(resultHeader, Dock.Top);

        var splitter = new GridSplitter
        {
            Height = 3,
            Background = Palette.Border,
            ResizeDirection = GridResizeDirection.Rows,
            HorizontalAlignment = HorizontalAlignment.Stretch
        };

        var grid = new AvaloniaGrid
        {
            RowDefinitions = new RowDefinitions("*,3,320"),
            Children = { editorArea, splitter, resultPanel }
        };
        AvaloniaGrid.SetRow(editorArea, 0);
        AvaloniaGrid.SetRow(splitter, 1);
        AvaloniaGrid.SetRow(resultPanel, 2);

        return grid;
    }

    private static Button ToolbarButton(string text, Func<Task> onClick)
    {
        var button = new Button
        {
            Content = text,
            FontSize = 12,
            Padding = new Thickness(9, 3),
            MinHeight = 26,
            Background = Brushes.Transparent
        };
        button.Click += async (_, _) => await onClick();
        return button;
    }

    private static Button PrimaryButton(string text, Func<Task> onClick)
    {
        var button = new Button
        {
            Content = text,
            FontSize = 12,
            Padding = new Thickness(12, 3),
            MinHeight = 26,
            Background = Palette.Accent,
            Foreground = Brushes.White
        };
        button.Click += async (_, _) => await onClick();
        return button;
    }

    private static Control Separator() => new Border
    {
        Width = 1,
        Height = 16,
        Margin = new Thickness(4, 0),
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
        _tabTitle.Text = descriptor.DisplayName + " · " + profile.Name;
        _connectionLabel.Text = descriptor.DisplayName + (profile.ConnectionString.Length > 0 ? " · 已连接" : string.Empty)
                                + (_session.ReadOnly ? " · 只读" : string.Empty);

        await _tree.LoadAsync(_session, profile.Name);
        SetStatus("已连接，正在载入元数据…");

        var session = _session;
        var container = await PickContainerAsync(session);
        var snapshot = await SchemaSnapshot.LoadAsync(session, container, 500, CancellationToken.None);
        _schema = snapshot;

        _breadcrumb.Text = profile.Name + " / " + container;
        _infoLabel.Text = descriptor.DisplayName + " · " + container + " · " + snapshot.TableCount + " 表 / "
                          + snapshot.ColumnCount + " 列 · 元数据 " + snapshot.LoadedIn.TotalMilliseconds.ToString("F0") + " ms";
        SetStatus("已连接 · 打字即检查，输入字母或点号自动补全");
        RunDiagnostics(silent: true);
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
        _resultFlags.Text = string.Empty;
        _connectionLabel.Text = "未连接";
        _tabTitle.Text = "DataSurf";
        _infoLabel.Text = string.Empty;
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
            _resultFlags.Text = outcome.Result.Truncated ? "已截断" : string.Empty;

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
            _resultFlags.Text = string.Empty;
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

    /// <summary>跑结构检查。silent 表示由打字触发，没发现问题时不覆盖状态栏。</summary>
    private void RunDiagnostics(bool silent)
    {
        if (_schema.TableCount == 0)
        {
            return;
        }

        var diagnostics = SqlDiagnostics.Run(_editor.Text ?? string.Empty, _schema.Tables);
        // 具体原因标在出错位置上（波浪线 + 悬停说明），状态栏只报数量
        _overlay.SetDiagnostics(diagnostics);

        if (diagnostics.Count == 0)
        {
            if (!silent)
            {
                SetStatus("没发现问题");
            }

            return;
        }

        SetStatus(diagnostics.Count + " 处问题", error: true);
    }

    private void OnTextEntered(object? sender, TextInputEventArgs e)
    {
        if (_suppressAutoComplete || _schema.TableCount == 0 || _session is null)
        {
            return;
        }

        var text = e.Text;
        if (string.IsNullOrEmpty(text) || text.Length != 1)
        {
            return;
        }

        var ch = text[0];
        var isWord = char.IsLetter(ch) || ch == '_';
        if (!isWord && ch != '.')
        {
            return;
        }

        if (_completion is { IsVisible: true })
        {
            return;
        }

        var document = _editor.Text ?? string.Empty;
        var caret = _editor.TextArea.Caret.Offset;
        if (isWord && PrefixLength(document, caret) < 2)
        {
            return;
        }

        Dispatcher.UIThread.Post(() => _ = CompleteAsync(quiet: true), DispatcherPriority.Background);
    }

    private async Task CompleteAsync(bool quiet = false)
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
            if (!quiet)
            {
                SetStatus("没有匹配的候选");
            }

            return;
        }

        _completion?.Close();
        var window = new CompletionWindow(_editor.TextArea);
        foreach (var item in items)
        {
            window.CompletionList.CompletionData.Add(new SqlCompletionData(item));
        }

        window.StartOffset = caret - PrefixLength(text, caret);
        window.EndOffset = caret;
        window.Closed += (_, _) =>
        {
            if (ReferenceEquals(_completion, window))
            {
                _completion = null;
            }
        };

        _completion = window;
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

        _suppressAutoComplete = true;
        _editor.Text = "select * from " + prefix + " limit 100;";
        _editor.TextArea.Caret.Offset = _editor.Text.Length;
        _suppressAutoComplete = false;

        _editor.Focus();
        SetStatus("已生成查询 · " + prefix);
    }

    internal void SetSql(string sql)
    {
        _suppressAutoComplete = true;
        _editor.Text = sql;
        _editor.TextArea.Caret.Offset = sql.Length;
        _suppressAutoComplete = false;
    }

    internal void CheckVisible() => RunDiagnostics(silent: false);

    /// <summary>自检用：弹出第一条诊断的就地提示。</summary>
    internal void ShowDiagnosticTip() => _overlay.ShowFirst();

    /// <summary>给无人值守自检用：数一下当前光标处能补出多少候选。</summary>
    internal async Task<int> CountCompletionsAsync()
    {
        var text = _editor.Text ?? string.Empty;
        var items = await new SqlCompletionProvider(_schema.Tables)
            .GetAsync(new CompletionRequest(text, _editor.TextArea.Caret.Offset, null, null), CancellationToken.None);
        return items.Count;
    }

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
