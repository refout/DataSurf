using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using AvaloniaEdit;
using AvaloniaEdit.CodeCompletion;
using AvaloniaGrid = Avalonia.Controls.Grid;
using DataSurf.Abstractions;
using DataSurf.Core;
using DataSurf.Core.Editing;
using DataSurf.Core.Export;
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
    private readonly DockTabStrip _resultTabs = new();
    private readonly DockTabStrip _docTabs = new();
    private readonly Panel _docHost = new();
    private readonly List<TableDocument> _tableDocs = new();
    private Control? _queryDoc;
    private Control? _resultPanel;
    private GridSplitter? _resultSplitter;
    private readonly TextBlock _breadcrumb = new();
    private readonly TextBlock _tabTitle = new();
    private readonly SelectableTextBlock _outputLog = new();
    private readonly SelectableTextBlock _planLog = new();
    private readonly ScrollViewer _planScroll = new()
    {
        HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
        VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
        Background = Palette.Background,
    };
    private readonly ScrollViewer _outputScroll = new()
    {
        HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
        VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
        Background = Palette.Background,
    };
    private readonly CheckBox _readOnly = new() { Content = "只读", FontSize = 12, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) };
    private readonly Button _beginTxButton = new();
    private readonly Button _commitTxButton = new();
    private readonly Button _rollbackTxButton = new();
    private StackPanel? _transactionBar;
    private readonly Avalonia.Controls.Shapes.Ellipse _connectionDot = new();
    private readonly Avalonia.Controls.Shapes.Ellipse _statusDot = new();
    private readonly SchemaTree _tree;
    private readonly ObjectPanel _objectPanel = new();
    private readonly MenuItem _showObjectDetail = new();
    private readonly TextBox _cellEditor = new();
    private readonly TextBlock _editSummary = new();
    private readonly Button _commitEditsButton = new();
    private readonly Button _revertEditsButton = new();
    private (int Row, int Column) _editingCell = (-1, -1);
    private bool _committingCell;
    private IReadOnlyList<ColumnInfo> _tableColumns = Array.Empty<ColumnInfo>();
    private string _targetSchema = string.Empty;
    private string _targetTable = string.Empty;
    private string _lastSql = string.Empty;
    private readonly DispatcherTimer _checkTimer;

    private IDbSession? _session;
    private SchemaSnapshot _schema = SchemaSnapshot.Empty;
    private CancellationTokenSource? _execution;
    private CompletionWindow? _completion;
    private bool _busy;
    private bool _suppressAutoComplete;
    private bool _showingOutput;

    public ShellWindow(SessionHost host)
    {
        _host = host;
        _providers = host.Providers;
        _tree = new SchemaTree(message => SetStatus(message), OpenTable);
        _tree.View.SelectionChanged += (_, _) => OnTreeSelectionChanged();
        _objectPanel.Closed += () => _showObjectDetail.IsChecked = false;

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

        _grid.CellEditRequested += ShowCellEditor;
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

        DockPanel.SetDock(_objectPanel, Dock.Right);
        root.Children.Add(_objectPanel);

        root.Children.Add(BuildWorkArea());
        return root;
    }

    /// <summary>
    /// 顶栏只有一行 41 高：品牌、项目名在左，数据源动作与连接状态在右。
    /// DataGrip 的实测值就是 41；原来拆成页签条加工具条两行，白白吃掉 30 像素。
    /// </summary>
    private Control BuildHeader()
    {
        var brand = new Border
        {
            Width = 20,
            Height = 20,
            CornerRadius = new CornerRadius(4),
            Background = Palette.Accent,
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock
            {
                Text = "DS",
                FontSize = 9,
                FontWeight = FontWeight.Bold,
                Foreground = Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            },
        };

        var project = new TextBlock
        {
            Text = "DataSurf",
            FontSize = 13,
            FontWeight = FontWeight.SemiBold,
            Foreground = Palette.Text,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8, 0, 0, 0),
        };

        var left = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(12, 0, 0, 0),
            Children = { brand, project, BuildMenu() },
        };

        var newQuery = IconButton("plus", "新建查询", () =>
        {
            SetSql("-- 新查询" + Environment.NewLine);
            _editor.Focus();
            return Task.CompletedTask;
        });

        var refresh = IconButton("refresh", "重新载入元数据", async () =>
        {
            if (_session is not null)
            {
                await _tree.LoadAsync(_session, "默认连接");
            }
        });

        _connectionDot.Width = 6;
        _connectionDot.Height = 6;
        _connectionDot.Fill = Palette.Muted;
        _connectionDot.VerticalAlignment = VerticalAlignment.Center;

        _connectionLabel.Text = "未连接";
        _connectionLabel.FontSize = 12;
        _connectionLabel.Foreground = Palette.Muted;
        _connectionLabel.VerticalAlignment = VerticalAlignment.Center;

        var connection = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(10, 0, 0, 0),
            Children = { _connectionDot, _connectionLabel },
        };

        var right = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 2,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 12, 0),
            Children =
            {
                newQuery,
                IconButton("plug", "连接数据源", ShowConnectAsync),
                IconButton("unplug", "断开连接", DisconnectAsync),
                refresh,
                Separator(),
                connection,
            },
        };

        // DockPanel 默认让最后一个子元素吃掉剩余空间，右侧动作会被挤到左边
        var bar = new DockPanel { Height = Tokens.Header, Background = Palette.Toolbar, LastChildFill = false };
        DockPanel.SetDock(left, Dock.Left);
        bar.Children.Add(left);
        DockPanel.SetDock(right, Dock.Right);
        bar.Children.Add(right);

        return new Border
        {
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Child = bar,
        };
    }

    /// <summary>
    	/// 编辑器页签：只出现在编辑区这一列，左栏不受影响——DataGrip 也是这样，
    	/// 页签条从编辑区起始，而不是横贯整个窗口。
    	/// </summary>
    private Control BuildEditorTabs()
    {
        _tabTitle.Text = "DataSurf";
        _tabTitle.FontSize = 12;
        _tabTitle.Foreground = Palette.TextStrong;
        _tabTitle.VerticalAlignment = VerticalAlignment.Center;

        var header = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 7,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new Avalonia.Controls.Shapes.Ellipse
                {
                    Width = 6,
                    Height = 6,
                    Fill = Palette.Success,
                    VerticalAlignment = VerticalAlignment.Center,
                },
                _tabTitle,
            },
        };

        var tabs = _docTabs;
        tabs.Margin = new Thickness(6, 0, 0, 0);
        tabs.Add(header);
        tabs.SelectedIndex = 0;
        tabs.SelectedIndexChanged += ShowDocument;

        var newQuery = IconButton("plus", "新建查询", () =>
        {
            ShowDocument(0);
            SetSql("-- 新查询" + Environment.NewLine);
            _editor.Focus();
            return Task.CompletedTask;
        });
        newQuery.Width = Tokens.ControlSmall;
        newQuery.Height = Tokens.ControlSmall;

        // 加号紧贴页签，不靠右——DataGrip 的新建页签也在页签后面
        var strip = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 2,
            VerticalAlignment = VerticalAlignment.Bottom,
            Children = { tabs, newQuery },
        };

        var bar = new DockPanel { Height = Tokens.Tab, Background = Palette.Background, LastChildFill = true };
        DockPanel.SetDock(strip, Dock.Left);
        bar.Children.Add(strip);
        return bar;
    }

    /// <summary>
    /// 编辑器工具条 28 高，只留执行相关的动作；连接与元数据刷新在顶栏。
    /// 面包屑并到这一行右侧，省掉单独一条。
    /// </summary>
    private Control BuildEditorToolbar()
    {
        var left = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 2,
            VerticalAlignment = VerticalAlignment.Center,
        };

        // DataGrip 的执行就是一个填满的绿三角，没有文字、没有底色、没有边框；
        // 工具条上唯一带字的东西留给事务那种状态开关
        left.Children.Add(RunButton());
        left.Children.Add(IconButton("terminal", "执行脚本，遇错中断", ExecuteScriptAsync));
        left.Children.Add(IconButton("activity", "查看当前语句的执行计划", ExplainAsync));
        left.Children.Add(IconButton("align", "格式化 SQL（Ctrl+Alt+L）", () =>
        {
            FormatSql();
            return Task.CompletedTask;
        }));
        left.Children.Add(Separator());
        left.Children.Add(BuildTransactionBar());

        _breadcrumb.Text = "datasurf_probe / public";
        _breadcrumb.FontSize = 12;
        _breadcrumb.Foreground = Palette.Faint;
        _breadcrumb.VerticalAlignment = VerticalAlignment.Center;
        _breadcrumb.TextTrimming = TextTrimming.CharacterEllipsis;
        _breadcrumb.Margin = new Thickness(Tokens.Space4, 0, Tokens.Space4, 0);

        // 只读是模式开关，放在右侧和面包屑一起，左边留给动作
        var right = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = Tokens.Space3,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { _readOnly, _breadcrumb },
        };

        var toolbar = new DockPanel { Background = Palette.Background, Height = Tokens.Toolbar, Margin = new Thickness(Tokens.Space3, 0, Tokens.Space4, 0), LastChildFill = false };
        DockPanel.SetDock(left, Dock.Left);
        toolbar.Children.Add(left);
        DockPanel.SetDock(right, Dock.Right);
        toolbar.Children.Add(right);

        return toolbar;
    }

    /// <summary>
    /// 事务按钮组：不在事务里只显示“开始”，进了事务换成“提交 / 回滚”。
    /// 状态来自 session 的 InTransaction，不是界面自己记的布尔值。
    /// </summary>
    private Control BuildTransactionBar()
    {
        _beginTxButton.Content = "开始事务";
        _commitTxButton.Content = "提交";
        _rollbackTxButton.Content = "回滚";

        // 事务是低频状态切换，DataGrip 里也只是一段无边框文字；描个框反而比工具条上所有图标都重
        foreach (var button in new[] { _beginTxButton, _commitTxButton, _rollbackTxButton })
        {
            button.FontSize = 12;
            button.Padding = new Thickness(Tokens.Space3, 1);
            button.MinHeight = Tokens.ControlSmall;
            button.CornerRadius = new CornerRadius(Tokens.Radius);
            button.BorderThickness = new Thickness(0);
            button.Foreground = Palette.Muted;
            button.VerticalAlignment = VerticalAlignment.Center;
        }

        _beginTxButton.Click += async (_, _) => await RunTransactionAsync("开启事务", static (s, t) => s.BeginAsync(t));
        _commitTxButton.Click += async (_, _) => await RunTransactionAsync("已提交", static (s, t) => s.CommitAsync(t));
        _rollbackTxButton.Click += async (_, _) => await RunTransactionAsync("已回滚", static (s, t) => s.RollbackAsync(t));

        _transactionBar = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 2,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { _beginTxButton, _commitTxButton, _rollbackTxButton },
        };

        UpdateTransactionBar();
        return _transactionBar;
    }

    private async Task RunTransactionAsync(string done, Func<IDbSession, CancellationToken, Task> action)
    {
        if (_session is null)
        {
            SetStatus("先连接一个数据源", error: true);
            return;
        }

        try
        {
            await action(_session, CancellationToken.None);
            SetStatus(done);
            AppendOutput(done);
        }
        catch (ProviderException ex)
        {
            SetStatus(ex.Message, error: true);
            AppendOutput("事务失败：" + ex.Message);
        }
        finally
        {
            UpdateTransactionBar();
        }
    }

    private void UpdateTransactionBar()
    {
        var inTransaction = _session?.InTransaction == true;
        _beginTxButton.IsVisible = !inTransaction;
        _commitTxButton.IsVisible = inTransaction;
        _rollbackTxButton.IsVisible = inTransaction;

        var enabled = _session is not null;
        _beginTxButton.IsEnabled = enabled;
        _commitTxButton.IsEnabled = enabled;
        _rollbackTxButton.IsEnabled = enabled;
    }

    /// <summary>
    /// 顶栏菜单。只放已经实现的动作，没实现的宁可不出现——
    /// 菜单里有灰项比没有更让人困惑。
    /// </summary>
    private Control BuildMenu()
    {
        var file = new MenuItem { Header = "文件" };
        file.Items.Add(Item("导出结果为 CSV…", () => ExportAsync("csv")));
        file.Items.Add(Item("导出结果为 JSON…", () => ExportAsync("json")));
        file.Items.Add(Item("导出为 INSERT 语句…", () => ExportAsync("insert")));
        file.Items.Add(new Separator());
        file.Items.Add(Item("退出", () =>
        {
            Close();
            return Task.CompletedTask;
        }));

        var edit = new MenuItem { Header = "编辑" };
        edit.Items.Add(Item("格式化 SQL\tCtrl+Alt+L", () =>
        {
            FormatSql();
            return Task.CompletedTask;
        }));
        edit.Items.Add(Item("执行光标处语句\tF5", ExecuteAsync));
        edit.Items.Add(Item("执行整个脚本", ExecuteScriptAsync));

        var view = new MenuItem { Header = "视图" };
        view.Items.Add(Item("结果", () =>
        {
            ShowResultTab(ResultTab.Data);
            return Task.CompletedTask;
        }));
        view.Items.Add(Item("输出", () =>
        {
            ShowResultTab(ResultTab.Output);
            return Task.CompletedTask;
        }));
        view.Items.Add(Item("执行计划", () =>
        {
            ShowResultTab(ResultTab.Plan);
            return Task.CompletedTask;
        }));
        view.Items.Add(new Separator());
        _showObjectDetail.Header = "对象详情";
        _showObjectDetail.ToggleType = MenuItemToggleType.CheckBox;
        _showObjectDetail.IsChecked = false;
        _showObjectDetail.Click += (_, _) => ToggleObjectPanel();
        view.Items.Add(_showObjectDetail);
        view.Items.Add(Item("会话与锁…", () =>
        {
            SessionsWindow.ShowAsync(this, _session);
            return Task.CompletedTask;
        }));
        view.Items.Add(new Separator());
        view.Items.Add(Item("全部展开", () =>
        {
            _tree.SetExpanded(true);
            return Task.CompletedTask;
        }));
        view.Items.Add(Item("全部折叠", () =>
        {
            _tree.SetExpanded(false);
            return Task.CompletedTask;
        }));

        return new Menu
        {
            Background = Brushes.Transparent,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8, 0, 0, 0),
            Items = { file, edit, view },
        };
    }

    private MenuItem Item(string header, Func<Task> action)
    {
        var item = new MenuItem { Header = header };
        item.Click += async (_, _) => await action();
        return item;
    }

    /// <summary>
    /// 导出当前结果。格式复用 CLI 那套 ResultWriter，界面不另写一份，
    /// 保证同一个结果从哪条入口导出都是同样的字面量。
    /// </summary>
    private async Task ExportAsync(string format)
    {
        var result = _grid.Result;
        if (result is null || result.Columns.Count == 0)
        {
            SetStatus("先执行一条查询再导出", error: true);
            return;
        }

        var extension = format switch { "json" => "json", "insert" => "sql", _ => "csv" };
        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "导出结果",
            SuggestedFileName = "result." + extension,
            DefaultExtension = extension,
            FileTypeChoices = new[]
            {
                new FilePickerFileType(extension.ToUpperInvariant()) { Patterns = new[] { "*." + extension } },
            },
        });

        if (file is null)
        {
            return;
        }

        var text = format switch
        {
            "json" => ResultWriter.ToJson(result),
            "insert" => ResultWriter.ToInsertStatements(GuessSchema(), GuessTable(), result),
            _ => ResultWriter.ToCsv(result),
        };

        await using var stream = await file.OpenWriteAsync();
        await using var writer = new StreamWriter(stream, new UTF8Encoding(false));
        await writer.WriteAsync(text);

        SetStatus("已导出 " + result.Rows.Count + " 行到 " + file.Name);
        AppendOutput("导出 " + format.ToUpperInvariant() + "：" + file.Path.LocalPath);
    }

    private string GuessSchema() => string.IsNullOrEmpty(_breadcrumb.Text) ? "public" : _breadcrumb.Text.Split('/')[^1].Trim();

    /// <summary>从当前语句里猜表名，猜不到就叫 exported_rows——INSERT 导出需要个落点。</summary>
    private string GuessTable()
    {
        var sql = " " + (_editor.Text ?? string.Empty).Replace("\n", " ", StringComparison.Ordinal) + " ";
        var index = sql.IndexOf(" from ", StringComparison.OrdinalIgnoreCase);
        if (index < 0)
        {
            return "exported_rows";
        }

        var rest = sql[(index + 6)..].TrimStart();
        var end = rest.IndexOfAny(new[] { ' ', ',', ';', '(', '\t' });
        var name = end < 0 ? rest : rest[..end];
        name = name.Trim('"');
        var dot = name.LastIndexOf('.');
        return dot > 0 ? name[(dot + 1)..].Trim('"') : name;
    }

    private Control BuildStatusBar()
    {
        _status.Text = "就绪";
        _status.FontSize = 12;
        _status.Foreground = Palette.Muted;
        _status.VerticalAlignment = VerticalAlignment.Center;
        _status.TextTrimming = TextTrimming.CharacterEllipsis;

        _infoLabel.Text = string.Empty;
        _infoLabel.FontSize = 12;
        _infoLabel.Foreground = Palette.Faint;
        _infoLabel.VerticalAlignment = VerticalAlignment.Center;

        _statusDot.Width = 6;
        _statusDot.Height = 6;
        _statusDot.Fill = Palette.Muted;
        _statusDot.VerticalAlignment = VerticalAlignment.Center;

        var left = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 7,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { _statusDot, _status },
        };

        var bar = new DockPanel { Margin = new Thickness(10, 0, 12, 0) };
        DockPanel.SetDock(_infoLabel, Dock.Right);
        bar.Children.Add(_infoLabel);
        bar.Children.Add(left);

        return new Border
        {
            Background = Palette.Toolbar,
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(0, 1, 0, 0),
            Height = Tokens.Status,
            Child = bar
        };
    }

    private Control BuildLeftPanel()
    {
        var panel = new DockPanel { Width = 300 };

        // 标题与动作同一行：只有四个动作，单独占一行会显得又空又散
        var header = new DockPanel
        {
            Height = Tokens.Tab,
            Margin = new Thickness(Tokens.Space4, 0, Tokens.Space2, Tokens.Space2),
            LastChildFill = false,
        };

        var title = new TextBlock
        {
            Text = "数据库资源管理器",
            FontSize = 12,
            FontWeight = FontWeight.SemiBold,
            Foreground = Palette.Muted,
            VerticalAlignment = VerticalAlignment.Center
        };
        header.Children.Add(title);

        var tools = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 1,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                IconButton("plus", "新建查询", () =>
                {
                    SetSql("-- 新查询" + Environment.NewLine);
                    _editor.Focus();
                    return Task.CompletedTask;
                }),
                IconButton("refresh", "重新载入结构", async () =>
                {
                    if (_session is not null)
                    {
                        await _tree.LoadAsync(_session, "默认连接");
                    }
                }),
                IconButton("chevron-down", "全部展开", () =>
                {
                    _tree.SetExpanded(true);
                    return Task.CompletedTask;
                }),
                IconButton("chevron-right", "全部折叠", () =>
                {
                    _tree.SetExpanded(false);
                    return Task.CompletedTask;
                }),
            },
        };
        DockPanel.SetDock(tools, Dock.Right);
        header.Children.Add(tools);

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

        // 当前行高亮与行号配色：没有这两条，光标在哪一行全靠找
        _editor.Options.HighlightCurrentLine = true;
        _editor.TextArea.TextView.CurrentLineBackground = new SolidColorBrush(Color.Parse("#1C1E21"));
        _editor.TextArea.TextView.CurrentLineBorder = new Pen(new SolidColorBrush(Color.Parse("#26282C")), 1);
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

        var tabs = BuildEditorTabs();

        _queryDoc = new DockPanel { Children = { BuildEditorToolbar(), _editor } };
        _docHost.Children.Add(_queryDoc);

        var work = new DockPanel();
        DockPanel.SetDock(tabs, Dock.Top);
        work.Children.Add(tabs);
        work.Children.Add(_docHost);

        _resultSplitter = new GridSplitter
        {
            Height = 3,
            Background = Palette.Border,
            ResizeDirection = GridResizeDirection.Rows,
            HorizontalAlignment = HorizontalAlignment.Stretch
        };

        _resultPanel = BuildResultPanel();

        var grid = new AvaloniaGrid
        {
            RowDefinitions = new RowDefinitions("*,3,320"),
            Children = { work, _resultSplitter, _resultPanel }
        };
        AvaloniaGrid.SetRow(work, 0);
        AvaloniaGrid.SetRow(_resultSplitter, 1);
        AvaloniaGrid.SetRow(_resultPanel, 2);

        return grid;
    }

    /// <summary>
    /// 结果区：页签在左（结果 / 输出），统计信息在右。
    /// 数据页签自己画网格，输出页签只是一段可选中的纯文本日志。
    /// </summary>
    private Control BuildResultPanel()
    {
        _resultSummary.FontFamily = FontFamily.Parse(Palette.MonoFont);
        _resultSummary.FontSize = 12;
        _resultSummary.Foreground = Palette.Muted;
        _resultSummary.VerticalAlignment = VerticalAlignment.Center;

        _resultFlags.FontSize = 12;
        _resultFlags.Foreground = Palette.Warning;
        _resultFlags.VerticalAlignment = VerticalAlignment.Center;

        // 有待提交的单元格修改时才出现的三个小件，平时不占位置
        _editSummary.FontSize = 11;
        _editSummary.Foreground = Palette.Edit;
        _editSummary.VerticalAlignment = VerticalAlignment.Center;
        _editSummary.IsVisible = false;

        _commitEditsButton.Content = "提交";
        _commitEditsButton.FontSize = 11;
        _commitEditsButton.Padding = new Thickness(6, 1);
        _commitEditsButton.MinHeight = 20;
        _commitEditsButton.Foreground = Palette.TextStrong;
        _commitEditsButton.Background = Palette.SurfaceAlt;
        _commitEditsButton.BorderThickness = new Thickness(1);
        _commitEditsButton.BorderBrush = Palette.Border;
        _commitEditsButton.IsVisible = false;
        _commitEditsButton.Click += async (_, _) => await CommitEditsAsync();

        _revertEditsButton.Content = "放弃";
        _revertEditsButton.FontSize = 11;
        _revertEditsButton.Padding = new Thickness(6, 1);
        _revertEditsButton.MinHeight = 20;
        _revertEditsButton.Foreground = Palette.Muted;
        _revertEditsButton.IsVisible = false;
        _revertEditsButton.Click += (_, _) =>
        {
            _grid.ClearEdits();
            UpdateEditBar();
        };

        var stats = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 12, 0),
            Children = { _editSummary, _commitEditsButton, _revertEditsButton, _resultSummary, _resultFlags },
        };

        var tabs = _resultTabs;
        tabs.VerticalAlignment = VerticalAlignment.Bottom;
        var header = new DockPanel { Height = Tokens.Tab, Background = Palette.SurfaceAlt, LastChildFill = false };
        DockPanel.SetDock(tabs, Dock.Left);
        header.Children.Add(tabs);
        DockPanel.SetDock(stats, Dock.Right);
        header.Children.Add(stats);

        tabs.Add(TabLabel("结果"));
        tabs.Add(TabLabel("输出"));
        tabs.Add(TabLabel("执行计划"));
        tabs.SelectedIndexChanged += index => ShowResultTab((ResultTab)index);

        _outputLog.FontFamily = FontFamily.Parse(Palette.MonoFont);
        _outputLog.FontSize = 12;
        _outputLog.Foreground = Palette.Muted;
        _outputLog.Margin = new Thickness(10, 6);
        _outputLog.TextWrapping = TextWrapping.NoWrap;

        _outputScroll.Content = _outputLog;
        _outputScroll.IsVisible = false;

        _planLog.FontFamily = FontFamily.Parse(Palette.MonoFont);
        _planLog.FontSize = 12;
        _planLog.Foreground = Palette.Code;
        _planLog.Margin = new Thickness(10, 6);
        _planLog.TextWrapping = TextWrapping.NoWrap;
        _planScroll.Content = _planLog;
        _planScroll.IsVisible = false;

        _cellEditor.FontFamily = FontFamily.Parse(Palette.MonoFont);
        _cellEditor.FontSize = 12;
        _cellEditor.Padding = new Thickness(6, 0);
        _cellEditor.MinHeight = 0;
        _cellEditor.BorderThickness = new Thickness(1);
        _cellEditor.BorderBrush = Palette.Accent;
        _cellEditor.Background = Palette.SurfaceAlt;
        _cellEditor.IsVisible = false;
        _cellEditor.KeyDown += OnCellEditorKeyDown;
        _cellEditor.LostFocus += (_, _) => CommitCellEditor(apply: true);

        var body = new Panel { Children = { _grid, _cellEditor, _outputScroll, _planScroll } };

        var panel = new DockPanel { Background = Palette.Background, Children = { header, body } };
        DockPanel.SetDock(header, Dock.Top);

        ShowResultTab(ResultTab.Data);
        return panel;
    }

    private enum ResultTab
    {
        Data,
        Output,
        Plan,
    }

    private static TextBlock TabLabel(string text) => new()
    {
        Text = text,
        FontSize = 12,
        VerticalAlignment = VerticalAlignment.Center,
    };

    private void ShowResultTab(ResultTab tab)
    {
        _showingOutput = tab == ResultTab.Output;
        _grid.IsVisible = tab == ResultTab.Data;
        _outputScroll.IsVisible = tab == ResultTab.Output;
        _planScroll.IsVisible = tab == ResultTab.Plan;

        if (_resultTabs is not null && _resultTabs.SelectedIndex != (int)tab)
        {
            _resultTabs.SelectedIndex = (int)tab;
        }
    }

    private void ShowPlan(string sql, QueryResult plan)
    {
        var lines = new System.Text.StringBuilder();
        lines.Append("语句  ").Append(Preview(sql)).Append('\n').Append('\n');
        if (plan.Columns.Count == 0)
        {
            lines.Append(plan.Message ?? "（没有返回执行计划）");
        }
        else
        {
            foreach (var row in plan.Rows)
            {
                lines.Append(string.Join("  ", row.Select(static v => v?.ToString() ?? "NULL"))).Append('\n');
            }
        }

        lines.Append('\n').Append("耗时 ").Append(plan.Elapsed.TotalMilliseconds.ToString("F1")).Append(" ms");
        _planLog.Text = lines.ToString();
        ShowResultTab(ResultTab.Plan);
    }

    /// <summary>往输出页签追加一行。时间戳用本地时间，和状态栏口径一致。</summary>
    private void AppendOutput(string message)
    {
        var line = DateTime.Now.ToString("HH:mm:ss") + "  " + message;
        _outputLog.Text = string.IsNullOrEmpty(_outputLog.Text) ? line : _outputLog.Text + Environment.NewLine + line;
        _outputScroll.ScrollToEnd();
    }

    private static string Preview(string sql)
    {
        var single = sql.Replace("\r", " ").Replace("\n", " ").Trim();
        while (single.Contains("  ", StringComparison.Ordinal))
        {
            single = single.Replace("  ", " ", StringComparison.Ordinal);
        }

        return single.Length <= 120 ? single : single[..120] + "…";
    }

    /// <summary>执行键：24 见方的空白按钮里放一枚 16 号实心三角，颜色照 DataGrip 抓到的 #4B7D4F。</summary>
    private Button RunButton()
    {
        var button = new Button
        {
            Classes = { "icon" },
            Content = Icons.Solid("play", Tokens.Icon, Palette.Run),
        };
        ToolTip.SetTip(button, "执行光标处语句或选中内容（F5 / Ctrl+Enter）");
        button.Click += async (_, _) => await ExecuteAsync();
        return button;
    }

    private static Button IconButton(string icon, string tooltip, Func<Task> onClick) =>
        IconButton(icon, tooltip, onClick, Palette.Muted);

    private static Button IconButton(string icon, string tooltip, Func<Task> onClick, IBrush brush)
    {
        var button = new Button
        {
            Classes = { "icon" },
            Content = Icons.View(icon, Tokens.Icon, brush),
        };
        ToolTip.SetTip(button, tooltip);
        button.Click += async (_, _) => await onClick();
        return button;
    }

    private static Button IconTextButton(string icon, string text, string tooltip, Func<Task> onClick, bool primary = false)
    {
        var content = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 7,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                Icons.View(icon, Tokens.IconSmall, primary ? Palette.Accent : Palette.Text),
                new TextBlock
                {
                    Text = text,
                    FontSize = Tokens.FontSmall,
                    Foreground = primary ? Palette.TextStrong : Palette.Text,
                    VerticalAlignment = VerticalAlignment.Center,
                },
            },
        };

        var button = new Button
        {
            Content = content,
            Padding = new Thickness(8, 1),
            MinHeight = Tokens.ControlSmall,
        };
        if (primary)
        {
            button.Classes.Add("run");
        }

        ToolTip.SetTip(button, tooltip);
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
        _connectionDot.Fill = Palette.Success;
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
        UpdateTransactionBar();
        AppendOutput("已连接 " + descriptor.DisplayName + " · " + container + " · " + snapshot.TableCount + " 表 / " + snapshot.ColumnCount + " 列 · 元数据 "
                     + snapshot.LoadedIn.TotalMilliseconds.ToString("F0") + " ms");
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
        _connectionDot.Fill = Palette.Muted;
        _connectionLabel.Text = "未连接";
        _tabTitle.Text = "DataSurf";
        _infoLabel.Text = string.Empty;
        _tree.View.Items.Clear();
        AppendOutput("已断开连接");
        UpdateTransactionBar();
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
        ShowDocument(0);
        SetStatus("执行中…");
        AppendOutput("执行：" + Preview(_editor.TextArea.Selection.IsEmpty
            ? _editor.Text ?? string.Empty
            : _editor.TextArea.Selection.GetText()));

        try
        {
            var selection = _editor.TextArea.Selection;
            var executed = selection.IsEmpty ? _editor.Text ?? string.Empty : selection.GetText();
            var outcome = selection.IsEmpty
                ? await _pipeline.RunAtCaretAsync(_session, _editor.Text ?? string.Empty, _editor.TextArea.Caret.Offset, token)
                : await _pipeline.RunAsync(_session, selection.GetText(), token);

            ApplyResult(outcome.Result);
            _lastSql = selection.IsEmpty
                ? StatementAtCaret(_editor.Text ?? string.Empty, _editor.TextArea.Caret.Offset)
                : executed;
            await RefreshEditabilityAsync(_lastSql);

            SetStatus("执行完成 · " + outcome.Result.Elapsed.TotalMilliseconds.ToString("F1") + " ms");
            AppendOutput(_resultSummary.Text ?? string.Empty);
        }
        catch (OperationCanceledException)
        {
            SetStatus("已取消");
            AppendOutput("执行已取消");
        }
        catch (ProviderException ex)
        {
            _grid.SetResult(null);
            _resultSummary.Text = string.Empty;
            _resultFlags.Text = string.Empty;
            SetStatus(ex.Message, error: true);
            AppendOutput("失败：" + ex.Message);
        }
        catch (Exception ex)
        {
            _grid.SetResult(null);
            SetStatus(ex.GetType().Name + "：" + ex.Message, error: true);
            AppendOutput("失败：" + ex.GetType().Name + "：" + ex.Message);
        }
        finally
        {
            _busy = false;
            _execution?.Dispose();
            _execution = null;
            UpdateTransactionBar();
        }
    }

    /// <summary>整段脚本逐条执行。任何一条失败都停下，前面的语句已经生效，界面如实显示停在哪。</summary>
    private async Task ExecuteScriptAsync()
    {
        if (_session is null)
        {
            SetStatus("先连接一个数据源", error: true);
            return;
        }

        if (_busy)
        {
            SetStatus("已有语句在执行", error: true);
            return;
        }

        _busy = true;
        _execution = new CancellationTokenSource();
        ShowDocument(0);
        SetStatus("执行脚本…");
        AppendOutput("执行脚本：" + Preview(_editor.Text ?? string.Empty));

        try
        {
            var outcomes = await _pipeline.RunScriptAsync(_session, _editor.Text ?? string.Empty, _execution.Token);
            var last = outcomes[^1];
            _grid.SetResult(last.Result);
            _resultSummary.Text = "脚本 " + outcomes.Count + " 条 · 最后一条 " + last.Result.Elapsed.TotalMilliseconds.ToString("F1") + " ms";
            _resultFlags.Text = string.Empty;

            foreach (var outcome in outcomes)
            {
                AppendOutput(outcome.Result.Elapsed.TotalMilliseconds.ToString("F1") + " ms  " + Preview(outcome.Statement));
            }

            SetStatus("脚本完成 · " + outcomes.Count + " 条");
            ShowResultTab(ResultTab.Data);
        }
        catch (OperationCanceledException)
        {
            SetStatus("已取消");
            AppendOutput("脚本已取消");
        }
        catch (ProviderException ex)
        {
            SetStatus(ex.Message, error: true);
            AppendOutput("脚本中断：" + ex.Message);
        }
        catch (Exception ex)
        {
            SetStatus(ex.GetType().Name + "：" + ex.Message, error: true);
            AppendOutput("脚本中断：" + ex.GetType().Name + "：" + ex.Message);
        }
        finally
        {
            _busy = false;
            _execution?.Dispose();
            _execution = null;
            UpdateTransactionBar();
        }
    }

    /// <summary>执行计划只看光标所在的那一条，不跑整段。</summary>
    /// <summary>把一次执行结果铺到界面上：网格、统计、截断标记，顺带复位待提交条。</summary>
    private void ApplyResult(QueryResult result)
    {
        _grid.SetResult(result);
        UpdateEditBar();
        _resultSummary.Text = result.Columns.Count > 0
            ? result.Rows.Count + " 行 · " + result.Columns.Count + " 列 · "
              + result.Elapsed.TotalMilliseconds.ToString("F1") + " ms"
            : "影响 " + result.AffectedRows + " 行 · "
              + result.Elapsed.TotalMilliseconds.ToString("F1") + " ms";
        _resultFlags.Text = result.Truncated ? "已截断" : string.Empty;
    }

    /// <summary>光标所在的那一条语句；光标落在空行上就取最后一条。</summary>
    private static string StatementAtCaret(string document, int caret)
    {
        var statements = StatementSplitter.Split(document);
        foreach (var statement in statements)
        {
            if (caret >= statement.Start && caret <= statement.Start + statement.Length)
            {
                return statement.Slice(document);
            }
        }

        return statements.Count > 0 ? statements[^1].Slice(document) : document;
    }

    private async Task ExplainAsync()
    {
        if (_session is null)
        {
            SetStatus("先连接一个数据源", error: true);
            return;
        }

        var document = _editor.Text ?? string.Empty;
        var caret = _editor.TextArea.Caret.Offset;
        var statements = StatementSplitter.Split(document);

        TextRange? target = null;
        foreach (var statement in statements)
        {
            if (caret >= statement.Start && caret <= statement.Start + statement.Length)
            {
                target = statement;
                break;
            }
        }

        if (target is null && statements.Count > 0)
        {
            target = statements[^1];
        }

        if (target is not { } range)
        {
            SetStatus("光标处没有可分析的语句", error: true);
            return;
        }

        var sql = range.Slice(document);
        try
        {
            var plan = await _session.ExplainAsync(sql, CancellationToken.None);
            ShowPlan(sql, plan);
            SetStatus("执行计划 · " + plan.Elapsed.TotalMilliseconds.ToString("F1") + " ms");
        }
        catch (ProviderException ex)
        {
            SetStatus(ex.Message, error: true);
            AppendOutput("执行计划失败：" + ex.Message);
        }
    }

    private void FormatSql()
    {
        var text = _editor.Text ?? string.Empty;
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        var caret = _editor.TextArea.Caret.Offset;
        var formatted = SqlFormatter.Format(text);
        if (string.Equals(formatted, text, StringComparison.Ordinal))
        {
            SetStatus("已经是排好的样子");
            return;
        }

        _suppressAutoComplete = true;
        _editor.Text = formatted;
        _editor.TextArea.Caret.Offset = Math.Min(caret, formatted.Length);
        _suppressAutoComplete = false;
        SetStatus("已格式化");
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

    private void OpenTable(string container, string table) => _ = OpenTableDocumentAsync(container, table);

    /// <summary>
    /// 双击表/视图：开的是这张表的数据页，不是把 select 语句塞进编辑器。
    /// 同一张表已经开着就切过去，重复双击不会叠出一堆一样的页签。
    /// </summary>
    private async Task OpenTableDocumentAsync(string container, string table)
    {
        var session = _session;
        if (session is null)
        {
            SetStatus("尚未连接");
            return;
        }

        var key = string.IsNullOrEmpty(container) ? table : container + "." + table;
        var existing = _tableDocs.FindIndex(doc => string.Equals(doc.Key, key, StringComparison.Ordinal));
        if (existing >= 0)
        {
            ShowDocument(existing + 1);
            return;
        }

        var document = new TableDocument(session, container, table);
        _tableDocs.Add(document);
        _docHost.Children.Add(document);

        var header = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                Icons.View("table", 13, Palette.Muted),
                new TextBlock
                {
                    Text = table,
                    FontSize = 12,
                    Foreground = Palette.TextStrong,
                    VerticalAlignment = VerticalAlignment.Center,
                },
            },
        };

        var index = _docTabs.Add(header);
        _docTabs.Select(index, raise: false);
        ShowDocument(index);
        SetStatus("正在读取 " + key);
        await document.ReloadAsync();
        SetStatus("已打开 " + key + " · " + _tableDocs[^1].RowSummary);
    }

    /// <summary>无人值守复核用：等价于在左树里双击一张表。</summary>
    internal Task OpenTableDocumentForTestAsync(string schema, string table) =>
        OpenTableDocumentAsync(schema, table);

    /// <summary>文档页切换：0 是查询编辑器，其余按打开顺序对应数据页。</summary>
    private void ShowDocument(int index)
    {
        _docTabs.Select(index, raise: false);
        var query = index <= 0;
        if (_queryDoc is not null)
        {
            _queryDoc.IsVisible = query;
        }

        for (var i = 0; i < _tableDocs.Count; i++)
        {
            _tableDocs[i].IsVisible = i + 1 == index;
        }

        // 结果区属于查询页：看表数据时把下半屏让给数据本身
        if (_resultPanel is not null)
        {
            _resultPanel.IsVisible = query;
        }

        if (_resultSplitter is not null)
        {
            _resultSplitter.IsVisible = query;
        }

        if (query)
        {
            _editor.Focus();
        }
    }

    /// <summary>视图菜单里的“对象详情”开关：关掉只是隐藏，选中的对象还留着。</summary>
    private void ToggleObjectPanel()
    {
        var show = _showObjectDetail.IsChecked == true;
        _objectPanel.IsVisible = show;
        if (show)
        {
            OnTreeSelectionChanged();
        }
    }

    private async void OnTreeSelectionChanged()
    {
        var session = _session;
        if (_showObjectDetail.IsChecked != true || session is null)
        {
            return;
        }

        if (_tree.View.SelectedItem is not TreeViewItem node || node.Tag is not ObjectRef reference)
        {
            return;
        }

        try
        {
            await _objectPanel.ShowAsync(session, reference.Container, reference.Name, reference.Kind);
        }
        catch (Exception ex)
        {
            SetStatus("读取对象详情失败：" + ex.Message, error: true);
        }
    }

    /// <summary>
    /// 就地编辑：把输入框贴到单元格上。DataGrip 也一样，双击之后原地改，
    /// 关闭时只记进待提交列表，不立刻发 UPDATE。
    /// </summary>
    private void ShowCellEditor(ResultGridView.CellEditRequest request)
    {
        var bounds = request.Bounds;
        if (bounds.Width < 40 || bounds.Y + bounds.Height > _grid.Bounds.Height)
        {
            return;
        }

        _editingCell = (request.ViewRow, request.Column);
        _cellEditor.Margin = new Thickness(bounds.X, bounds.Y, 0, 0);
        _cellEditor.Width = Math.Max(80, bounds.Width);
        _cellEditor.Height = bounds.Height;
        _cellEditor.Text = request.Text == "NULL" ? string.Empty : request.Text;
        _cellEditor.IsVisible = true;
        _cellEditor.Focus();
        _cellEditor.SelectAll();
    }

    private void OnCellEditorKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            CommitCellEditor(apply: true);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            CommitCellEditor(apply: false);
            e.Handled = true;
        }
    }

    private void CommitCellEditor(bool apply)
    {
        if (_committingCell || _editingCell.Row < 0)
        {
            return;
        }

        _committingCell = true;
        try
        {
            var (row, column) = _editingCell;
            _editingCell = (-1, -1);
            _cellEditor.IsVisible = false;

            if (apply)
            {
                var text = _cellEditor.Text ?? string.Empty;
                _grid.SetCellValue(row, column, string.Equals(text, "NULL", StringComparison.OrdinalIgnoreCase) ? null : text);
                UpdateEditBar();
            }

            _grid.Focus();
        }
        finally
        {
            _committingCell = false;
        }
    }

    private void UpdateEditBar()
    {
        var count = _grid.EditCount;
        _editSummary.Text = count == 0 ? string.Empty : count + " 项待提交";
        _editSummary.IsVisible = count > 0;
        _commitEditsButton.IsVisible = count > 0;
        _revertEditsButton.IsVisible = count > 0;
    }

    /// <summary>
    /// 提交所有改动。每一行一条参数化 UPDATE，值不拼进 SQL；
    /// 主键从表结构里取，没有主键的表压根不会进入可编辑状态。
    /// </summary>
    private async Task CommitEditsAsync()
    {
        if (_session is null || !_grid.HasEdits)
        {
            return;
        }

        if (_tableColumns.Count == 0)
        {
            SetStatus("没有读到目标表结构，无法生成 UPDATE", error: true);
            return;
        }

        var result = _grid.Result;
        if (result is null)
        {
            return;
        }

        var names = result.Columns.Select(static column => column.Name).ToArray();
        var affected = 0;
        try
        {
            foreach (var (row, cells) in _grid.PendingEdits())
            {
                var changes = new List<CellChange>();
                foreach (var (column, value) in cells)
                {
                    if (column < 0 || column >= names.Length)
                    {
                        continue;
                    }

                    changes.Add(new CellChange(names[column], value));
                }

                if (changes.Count == 0)
                {
                    continue;
                }

                var originals = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
                for (var i = 0; i < names.Length && i < row.Length; i++)
                {
                    originals[names[i]] = row[i];
                }

                var plan = UpdatePlanner.Plan(_targetSchema, _targetTable, _tableColumns, originals, changes);
                var outcome = await _session.ExecuteWithParametersAsync(
                    plan.Sql,
                    plan.Parameters,
                    DataSurf.Abstractions.SqlParameterStyle.Named,
                    CancellationToken.None);
                affected += Math.Max(0, outcome.AffectedRows);
                AppendOutput("UPDATE：" + Preview(plan.Sql));
            }

            _grid.ClearEdits();
            UpdateEditBar();
            SetStatus("已提交 " + affected + " 行修改");

            if (!string.IsNullOrWhiteSpace(_lastSql))
            {
                await RerunAsync(_lastSql);
            }
        }
        catch (ProviderException ex)
        {
            SetStatus(ex.Message, error: true);
            AppendOutput("提交失败：" + ex.Message);
        }
    }

    /// <summary>提交之后按原语句重跑一遍，界面上的值就是库里的值。</summary>
    private async Task RerunAsync(string sql)
    {
        if (_session is null)
        {
            return;
        }

        try
        {
            var outcome = await _pipeline.RunAsync(_session, sql, CancellationToken.None);
            ApplyResult(outcome.Result);
        }
        catch (ProviderException ex)
        {
            SetStatus("重新查询失败：" + ex.Message, error: true);
        }
    }

    /// <summary>
    /// 结果是不是某张表、这张表有没有主键：两个条件都满足才允许就地改。
    /// 目标表从刚执行的 from 子句里取，取不到就用左树双击进来的那张。
    /// </summary>
    private async Task RefreshEditabilityAsync(string sql)
    {
        _grid.Editable = false;
        _tableColumns = Array.Empty<ColumnInfo>();

        var session = _session;
        if (session is null)
        {
            return;
        }

        var (schema, table) = ResolveTargetTable(sql);
        if (table.Length == 0)
        {
            return;
        }

        try
        {
            var columns = await session.GetColumnsAsync(schema, table, CancellationToken.None);
            var keys = columns.Where(static column => column.IsPrimaryKey).ToArray();
            var result = _grid.Result;
            if (keys.Length == 0 || result is null)
            {
                return;
            }

            var visible = result.Columns.Select(static column => column.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (keys.Any(key => !visible.Contains(key.Name)))
            {
                // 结果里没有主键列，就没法定位行；这种查询保持只读
                return;
            }

            _tableColumns = columns;
            _targetSchema = schema;
            _targetTable = table;
            _grid.Editable = !session.ReadOnly;
        }
        catch (ProviderException)
        {
            // 结构读不到就是不可编辑，不是错误路径
        }
    }

    /// <summary>从 from 子句取第一张表；没有 from 就退回左树里最后打开的那张。</summary>
    private (string Schema, string Table) ResolveTargetTable(string sql)
    {
        var match = System.Text.RegularExpressions.Regex.Match(
            sql,
            @"\bfrom\s+(""?[\w$]+""?(?:\s*\.\s*""?[\w$]+""?)?)",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        if (match.Success)
        {
            var parts = match.Groups[1].Value.Replace("\"", string.Empty)
                .Split('.', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            return parts.Length == 2 ? (parts[0], parts[1]) : (GuessSchema(), parts[0]);
        }

        return (_targetSchema.Length > 0 ? _targetSchema : GuessSchema(), _targetTable);
    }

    internal void SetSql(string sql)
    {
        _suppressAutoComplete = true;
        _editor.Text = sql;
        _editor.TextArea.Caret.Offset = sql.Length;
        _suppressAutoComplete = false;
    }

    internal void CheckVisible() => RunDiagnostics(silent: false);

    /// <summary>自检：直接打开某个表的对象详情，验证右侧面板的取数与排版。</summary>
    internal async Task ShowObjectDetailAsync(string schema, string table)
    {
        if (_session is null)
        {
            return;
        }

        _showObjectDetail.IsChecked = true;
        _objectPanel.IsVisible = true;
        await _objectPanel.ShowAsync(_session, schema, table, "table");
    }

    /// <summary>自检：假装改了一格，检查绿色角标与待提交条。</summary>
    internal void DebugEditCell(int row, int column, string value)
    {
        _grid.SetCellValue(row, column, value);
        UpdateEditBar();
    }

    /// <summary>自检：把待提交的改动真的写回库，验证 UpdatePlanner 这条路能跑通。</summary>
    internal async Task<bool> DebugCommitAsync()
    {
        if (!_grid.HasEdits)
        {
            return false;
        }

        await CommitEditsAsync();
        return !_grid.HasEdits;
    }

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
            return;
        }

        if (e.Key == Key.L && e.KeyModifiers.HasFlag(KeyModifiers.Control) && e.KeyModifiers.HasFlag(KeyModifiers.Alt))
        {
            e.Handled = true;
            FormatSql();
        }
    }

    private void SetStatus(string message, bool error = false)
    {
        _status.Text = message;
        _status.Foreground = error ? Palette.Error : Palette.Muted;
        _statusDot.Fill = error ? Palette.Error : Palette.Success;
    }
}
