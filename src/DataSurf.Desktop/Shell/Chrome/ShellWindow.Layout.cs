using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform;
using AvaloniaGrid = Avalonia.Controls.Grid;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Shell.Chrome;
/// <summary>
/// 控件树、工具条、侧栏与状态条的构建装配。
/// </summary>
internal sealed partial class ShellWindow
{
    /// <summary>窗口与任务栏图标，取自 brand/datasurf-icon.svg 栅格化的 512 px 图。</summary>
    private static WindowIcon LoadAppIcon()
    {
        using var stream = AssetLoader.Open(new Uri("avares://DataSurf.Desktop/Assets/appicon.png"));
        return new WindowIcon(stream);
    }

    /// <summary>窗口骨架：底部状态栏、左侧结构树、右侧对象面板，中间工作区。</summary>
    private Control BuildLayout()
    {
        var root = new DockPanel();

        var statusBar = BuildStatusBar();
        DockPanel.SetDock(statusBar, Dock.Bottom);
        root.Children.Add(statusBar);

        var mainBar = BuildMainToolbar();
        DockPanel.SetDock(mainBar, Dock.Top);
        root.Children.Add(mainBar);

        var left = BuildLeftPanel();
        DockPanel.SetDock(left, Dock.Left);
        root.Children.Add(left);

        DockPanel.SetDock(_outline, Dock.Right);
        root.Children.Add(_outline);

        DockPanel.SetDock(_historyPanel, Dock.Right);
        root.Children.Add(_historyPanel);

        DockPanel.SetDock(_auditPanel, Dock.Right);
        root.Children.Add(_auditPanel);

        DockPanel.SetDock(_objectPanel, Dock.Right);
        root.Children.Add(_objectPanel);

        DockPanel.SetDock(_projectView!, Dock.Right);
        root.Children.Add(_projectView!);

        root.Children.Add(BuildWorkArea());

        // 搜索面板浮在工作区之上，隐藏时不占位也不吃鼠标
        return new Avalonia.Controls.Grid { Children = { root, _search, _switcher, _quickDoc, _toast } };
    }

    /// <summary>
    /// 窗口级工具条：DataGrip 把主菜单、搜索、设置和全局动作放在标题栏下面一条。
    /// 编辑器自己的执行/事务工具条仍留在编辑页签下面，两层不混。
    /// </summary>
    private Control BuildMainToolbar()
    {
        var menu = BuildMenu();
        var left = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = Tokens.GroupGap,
            VerticalAlignment = VerticalAlignment.Center,
        };
        left.Children.Add(new Border { Width = 1, Height = 16, Background = Palette.Border, Margin = new Thickness(Tokens.IconTextGap, 0) });
        left.Children.Add(BuildWindowDatabaseChip());
        left.Children.Add(new Border { Width = 1, Height = 16, Background = Palette.Border, Margin = new Thickness(Tokens.IconTextGap, 0) });
        left.Children.Add(IconButton("search", Ui.T("Search Everywhere Tooltip"), () =>
        {
            OpenSearch();
            return Task.CompletedTask;
        }));
        left.Children.Add(IconButton("settings", Ui.T("Settings Tooltip"), () =>
        {
            ShowSettings();
            return Task.CompletedTask;
        }));

        var barPanel = new DockPanel
        {
            Height = 34,
            Background = Palette.Toolbar,
            Margin = new Thickness(0),
        };
        DockPanel.SetDock(menu, Dock.Left);
        barPanel.Children.Add(menu);
        DockPanel.SetDock(left, Dock.Left);
        barPanel.Children.Add(left);

        var right = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = Tokens.GroupGap,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, Tokens.GroupGap, 0),
        };
        right.Children.Add(IconButton("history", Ui.T("Execution History Tooltip"), () =>
        {
            ToggleHistoryPanel();
            return Task.CompletedTask;
        }));
        right.Children.Add(IconButton("activity", Ui.T("Server Status Tooltip"), () =>
        {
            var live = _session;
            if (live is null)
            {
                SetStatus("尚未连接，无法查看服务器状态");
                return Task.CompletedTask;
            }

            StatusWindow.For(live, live.Descriptor).Show(this);
            return Task.CompletedTask;
        }));
        DockPanel.SetDock(right, Dock.Right);
        barPanel.Children.Add(right);

        _toolbarBorder = new Border
        {
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Child = barPanel,
        };
        return _toolbarBorder;
    }

    /// <summary>语言切换后重建工具条内部内容：主菜单与全局按钮提示立即跟随，无需重开窗口。</summary>
    private void RebuildMainToolbar()
    {
        if (_toolbarBorder is null)
        {
            return;
        }

        // 工具条重建时，字段级 TextBlock 仍挂在旧面板上；先摘下来再挂到新面板，避免重复挂父异常。
        DetachFromParent(_windowDatabaseLabel);

        var fresh = BuildMainToolbar();
        _toolbarBorder.Child = ((Border)fresh).Child;
    }

    private static void DetachFromParent(Control control)
    {
        if (control.Parent is Panel panel)
        {
            panel.Children.Remove(control);
        }
    }

    private void BuildToast()
    {
        _toastText.FontSize = 12;
        _toastText.Foreground = Palette.TextStrong;
        _toastText.TextWrapping = TextWrapping.Wrap;
        _toast.Child = _toastText;
        _toast.Background = Palette.SurfaceAlt;
        _toast.BorderBrush = Palette.Border;
        _toast.BorderThickness = new Thickness(1);
        SplitterStyles.ApplyOverlay(_toast);
        _toast.Padding = new Thickness(Tokens.PanelInset, Tokens.GroupGap);
        _toast.MaxWidth = 380;
        _toast.Margin = new Thickness(0, 0, 20, 44);
        _toast.HorizontalAlignment = HorizontalAlignment.Right;
        _toast.VerticalAlignment = VerticalAlignment.Bottom;
        _toast.IsHitTestVisible = false;
        _toast.IsVisible = false;
    }

    /// <summary>编辑器页签条：页签 + 新建查询按钮。</summary>
    private Control BuildEditorTabs()
    {
        _tabTitle.Text = "DataSurf";
        _tabTitle.FontSize = 12;
        _tabTitle.Foreground = Palette.TextStrong;
        _tabTitle.VerticalAlignment = VerticalAlignment.Center;

        var header = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = Tokens.IconTextGap,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                _tabBrand,
                _tabTitle,
            },
        };

        var tabs = _docTabs;
        tabs.Margin = new Thickness(Tokens.GroupGap, 0, 0, 0);
        _activeQuery = new QueryDocument
        {
            Title = Ui.T("Query"),
            HeaderText = _tabTitle,
            Text = DefaultQueryText,
            SavedText = DefaultQueryText,
        };
        _queryDocs.Add(_activeQuery);
        _docOrder.Add(_activeQuery);
        tabs.Add(header, closable: true);
        tabs.SelectedIndex = 0;
        tabs.SelectedIndexChanged += ShowDocument;
        tabs.CloseRequested += CloseDocument;

        var newQuery = IconButton("plus", "新建查询页", () =>
        {
            AddQueryTab();
            return Task.CompletedTask;
        });

        var strip = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = Tokens.GroupGap,
            Children = { tabs, newQuery },
        };

        // 页签条：底色与编辑器区分，底部一条细线；选中页签用不透明底色盖住细线，看起来和内容连成一体
        var stripHost = new DockPanel { Children = { strip } };
        DockPanel.SetDock(strip, Dock.Left);
        strip.VerticalAlignment = VerticalAlignment.Bottom;
        var hairline = new Border
        {
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(0, 0, 0, 1),
            VerticalAlignment = VerticalAlignment.Bottom,
            IsHitTestVisible = false,
        };
        return new Panel { Background = Palette.SurfaceAlt, Children = { hairline, stripHost } };
    }

    /// <summary>编辑器工具条：执行、脚本、计划 | 格式化、历史、事务；菜单放在最右。</summary>
    private Control BuildEditorToolbar()
    {
        var left = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = Tokens.GroupGap,
            VerticalAlignment = VerticalAlignment.Center,
        };

        // 执行组在前，编辑组在后；菜单不属于编辑器动作，挂到最右侧
        left.Children.Add(RunButton());
        left.Children.Add(IconButton("terminal", "执行脚本，遇错中断", ExecuteScriptAsync));
        left.Children.Add(IconButton("activity", "查看当前语句的执行计划", ExplainAsync));
        left.Children.Add(Separator());
        left.Children.Add(IconButton("align", "格式化 SQL（Ctrl+Alt+L）", () =>
        {
            FormatSql();
            return Task.CompletedTask;
        }));
        left.Children.Add(IconButton("history", "本地历史（Ctrl+Shift+H）", ShowFileHistoryAsync));
        left.Children.Add(BuildActionsButton());
        left.Children.Add(BuildReconnectButton());

        var right = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = Tokens.GroupGap,
            VerticalAlignment = VerticalAlignment.Center,
        };
        right.Children.Add(_databaseChip);
        right.Children.Add(BuildTransactionBar());

        // 工具条固定 32px 高：数据源胶囊/事务键 24px，上下各留 4px；动作按钮 28px 垂直居中。
        var bar = new DockPanel
        {
            Height = Tokens.ToolbarRowHeight,
            MinHeight = Tokens.ToolbarRowHeight,
            Background = Palette.Background,
            Margin = new Thickness(Tokens.GroupGap, 0, Tokens.GroupGap, 0),
            LastChildFill = false,
        };
        DockPanel.SetDock(right, Dock.Right);
        bar.Children.Add(right);
        bar.Children.Add(left);
        _editorToolbarBar = bar;
        _editorToolbarLeft = left;
        _editorToolbarRight = right;
        return bar;
    }

    /// <summary>窗口级数据库入口：DataGrip 的库名一直在左上角，不跟随编辑器页签消失。</summary>
    private Button BuildWindowDatabaseChip()
    {
        _windowDatabaseLabel.Text = Ui.T("Not Connected");
        _windowDatabaseLabel.FontSize = 12;
        _windowDatabaseLabel.Foreground = Palette.Muted;
        _windowDatabaseLabel.VerticalAlignment = VerticalAlignment.Center;
        _windowDatabaseLabel.TextTrimming = TextTrimming.CharacterEllipsis;
        _windowDatabaseLabel.MaxWidth = 150;

        var content = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = Tokens.IconTextGap,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                Icons.View("database", 13, Palette.Accent),
                _windowDatabaseLabel,
                Icons.View("chevron-down", 10, Palette.Faint),
            },
        };

        var button = new Button
        {
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Height = 28,
            MinHeight = 28,
            MinWidth = 92,
            MaxWidth = 220,
            Padding = new Thickness(Tokens.GroupGap, 0, Tokens.GroupGap, 0),
            Margin = new Thickness(Tokens.IconTextGap, 0, Tokens.IconTextGap, 0),
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            VerticalContentAlignment = VerticalAlignment.Center,
            Content = content,
        };
        ToolTip.SetTip(button, Ui.T("Current Data Source And Database"));
        AutomationProperties.SetName(button, Ui.T("Current Database"));
        button.Click += async (_, _) => await ShowDatabasePickerAsync(button);
        _windowDatabaseChip = button;
        return button;
    }

    /// <summary>
    /// 编辑器上方的数据源/数据库选择器。DataGrip 这里不是一块静态文字：
    /// 点开能换数据源、换库、编辑连接，连未连接时也能从这里直接选一条连接。
    /// </summary>
    private Button BuildDatabaseChip()
    {
        _databaseLabel.Text = Ui.T("Not Connected");
        _databaseLabel.FontSize = 11;
        _databaseLabel.Foreground = Palette.Muted;
        _databaseLabel.VerticalAlignment = VerticalAlignment.Center;
        _databaseLabel.TextTrimming = TextTrimming.CharacterEllipsis;

        var content = new DockPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            LastChildFill = true,
        };

        var chevron = Icons.View("chevron-down", 10, Palette.Faint);
        DockPanel.SetDock(chevron, Dock.Right);
        content.Children.Add(chevron);
        content.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = Tokens.IconTextGap,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                Icons.View("database", 12, Palette.Faint),
                _databaseLabel,
            },
        });

        var chip = new Button
        {
            Background = Palette.SurfaceAlt,
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(3),
            Height = Tokens.ToolbarControlHeight,
            MinHeight = Tokens.ToolbarControlHeight,
            MaxWidth = 228,
            Padding = new Thickness(Tokens.GroupGap, 0, Tokens.GroupGap, 0),
            Margin = new Thickness(0, 0, Tokens.IconTextGap, 0),
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            VerticalContentAlignment = VerticalAlignment.Center,
            Content = content,
        };
        ToolTip.SetTip(chip, Ui.T("Select Data Source And Database"));
        AutomationProperties.SetName(chip, Ui.T("Current Data Source And Database"));
        chip.Click += async (_, _) => await ShowDatabasePickerAsync();
        return chip;
    }

    private Control BuildTransactionBar()
    {
        _beginTxItem.Header = Ui.T("Begin Transaction");
        _commitTxItem.Header = Ui.T("Commit");
        _rollbackTxItem.Header = Ui.T("Rollback");
        _beginTxItem.Click += async (_, _) => await RunTransactionAsync("开启事务", static (s, t) => s.BeginAsync(t));
        _commitTxItem.Click += async (_, _) => await RunTransactionAsync("已提交", static (s, t) => s.CommitAsync(t));
        _rollbackTxItem.Click += async (_, _) => await RunTransactionAsync("已回滚", static (s, t) => s.RollbackAsync(t));

        _txButton.VerticalAlignment = VerticalAlignment.Center;
        _txButton.Height = Tokens.ToolbarControlHeight;
        _txButton.MinHeight = Tokens.ToolbarControlHeight;
        _txButton.Padding = new Thickness(Tokens.GroupGap, 0, Tokens.GroupGap, 0);
        _txButton.FontSize = 11;
        _txButton.Background = Brushes.Transparent;
        _txButton.BorderThickness = new Thickness(0);
        _txButton.HorizontalContentAlignment = HorizontalAlignment.Center;
        _txButton.VerticalContentAlignment = VerticalAlignment.Center;
        _txButton.Flyout = new MenuFlyout { Items = { _beginTxItem, _commitTxItem, _rollbackTxItem } };
        ToolTip.SetTip(_txButton, Ui.T("Transaction Bar Tip"));

        _commitButton.Content = Icons.View("check", Tokens.Icon, Palette.Success);
        _commitButton.Classes.Add("icon");
        _commitButton.VerticalAlignment = VerticalAlignment.Center;
        ToolTip.SetTip(_commitButton, Ui.T("Commit Transaction"));
        _commitButton.Click += async (_, _) => await RunTransactionAsync("已提交", static (s, t) => s.CommitAsync(t));

        _rollbackButton.Content = Icons.View("undo", Tokens.Icon, Palette.Muted);
        _rollbackButton.Classes.Add("icon");
        _rollbackButton.VerticalAlignment = VerticalAlignment.Center;
        ToolTip.SetTip(_rollbackButton, Ui.T("Rollback Transaction"));
        _rollbackButton.Click += async (_, _) => await RunTransactionAsync("已回滚", static (s, t) => s.RollbackAsync(t));

        UpdateTransactionBar();
        return new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = Tokens.GroupGap,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { _txButton, _commitButton, _rollbackButton },
        };
    }

    /// <summary>隧道断了才出现；没有未提交事务时才允许点。</summary>
    private Control BuildReconnectButton()
    {
        _reconnect.Content = Icons.View("plug", Tokens.Icon, Palette.Muted);
        _reconnect.Classes.Add("icon");
        _reconnect.VerticalAlignment = VerticalAlignment.Center;
        _reconnect.IsVisible = false;
        ToolTip.SetTip(_reconnect, Ui.T("Reconnect Tunnel Broken"));
        _reconnect.Click += async (_, _) => await ReconnectTunnelAsync();
        return _reconnect;
    }

    private Control BuildStatusBar()
    {
        _status.Text = Ui.T("Ready");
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

        _envBadge.Text = Ui.T("Production");
        _envBadge.FontSize = 11;
        _envBadge.FontWeight = FontWeight.SemiBold;
        _envBadge.Foreground = Palette.Error;
        _envBadge.VerticalAlignment = VerticalAlignment.Center;
        _envBadge.IsVisible = false;

        var left = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = Tokens.GroupGap,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { _statusDot, _status, _envBadge },
        };

        // 右侧只放"我在哪"和只读开关，动作类按钮一律在工具条
        _breadcrumb.FontSize = 12;
        _breadcrumb.Foreground = Palette.Faint;
        _breadcrumb.VerticalAlignment = VerticalAlignment.Center;
        _breadcrumb.TextTrimming = TextTrimming.CharacterEllipsis;
        _breadcrumb.Margin = new Thickness(Tokens.GroupGap, 0, Tokens.GroupGap, 0);

        ToolTip.SetTip(_readOnly, Ui.T("Read Only Mode"));
        AutomationProperties.SetName(_readOnly, Ui.T("Read Only Mode"));
        _readOnly.VerticalAlignment = VerticalAlignment.Center;

        var right = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = Tokens.GroupGap,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { _infoLabel, _breadcrumb, _readOnly },
        };

        var bar = new DockPanel { Margin = new Thickness(Tokens.PanelInset, 0, Tokens.PanelInset, 0) };
        DockPanel.SetDock(right, Dock.Right);
        bar.Children.Add(right);
        bar.Children.Add(left);

        _statusBarBorder = new Border
        {
            // 总高 = 1px 上边框 + 24 内容区：右侧锁形开关是 24 的方框，内容区低于 24 会把底边顶出客户区
            Height = 25,
            MinHeight = 25,
            Background = Palette.Toolbar,
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(0),
            Child = bar
        };
        return _statusBarBorder;
    }

    private Control BuildLeftPanel()
    {
        var panel = new DockPanel { Width = 300 };

        var header = new Border
        {
            Height = 30,
            Padding = new Thickness(Tokens.PanelInset, 0, Tokens.PanelInset, 0),
            Background = Palette.Surface,
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Child = new TextBlock
            {
                Text = "数据库资源管理器",
                FontSize = 12,
                FontWeight = FontWeight.SemiBold,
                Foreground = Palette.TextStrong,
                VerticalAlignment = VerticalAlignment.Center,
            },
        };
        DockPanel.SetDock(header, Dock.Top);
        panel.Children.Add(header);

        // 顶栏只留工具栏，不再单独占一行标题；顺序照 DataGrip：
        // 新建、数据源属性 | 刷新、折叠 | 控制台、新建表、DDL、跳转 | 视图选项
        var ddl = new Button
        {
            Classes = { "icon" },
            Width = 32,
            Content = new TextBlock
            {
                Text = "DDL",
                FontSize = 10,
                Foreground = Palette.Text,
                VerticalAlignment = VerticalAlignment.Center,
            },
        };
        ToolTip.SetTip(ddl, "查看选中对象的 DDL");
        ddl.Click += (_, _) =>
        {
            if (_tree.SelectedObject is { } reference)
            {
                _ = ShowDefinitionAsync(reference);
            }
            else
            {
                SetStatus("先在结构树里选中一个对象", error: true);
            }
        };

        var newItem = new MenuItem { Header = "数据源…", Icon = Icons.View("database", Tokens.IconSize, Palette.Muted) };
        newItem.Click += (_, _) => _ = ShowNewDataSourceWizardAsync();
        var newQueryItem = new MenuItem { Header = "查询控制台", Icon = Icons.View("terminal", Tokens.IconSize, Palette.Muted) };
        newQueryItem.Click += (_, _) => AddQueryTab();
        var newTableItem = new MenuItem { Header = "表…", Icon = Icons.View("table", Tokens.IconSize, Palette.Muted) };
        newTableItem.Click += (_, _) => _ = CreateTableInteractiveAsync();
        var newDatabaseItem = new MenuItem { Header = "数据库…", Icon = Icons.View("database", Tokens.IconSize, Palette.Muted) };
        newDatabaseItem.Click += (_, _) => _ = CreateDatabaseInteractiveAsync();
        var newSchemaItem = new MenuItem { Header = "架构…", Icon = Icons.View("folder", Tokens.IconSize, Palette.Muted) };
        newSchemaItem.Click += (_, _) => _ = CreateSchemaInteractiveAsync();
        var newViewItem = new MenuItem { Header = "视图…", Icon = Icons.View("view", Tokens.IconSize, Palette.Muted) };
        newViewItem.Click += (_, _) => _ = CreateViewInteractiveAsync();
        var newSequenceItem = new MenuItem { Header = "序列…", Icon = Icons.View("sequence", Tokens.IconSize, Palette.Muted) };
        newSequenceItem.Click += (_, _) => _ = CreateSequenceInteractiveAsync();
        var newFunctionItem = new MenuItem { Header = "函数…", Icon = Icons.View("function", Tokens.IconSize, Palette.Muted) };
        newFunctionItem.Click += (_, _) => _ = CreateRoutineInteractiveAsync(null, procedure: false);
        var newProcedureItem = new MenuItem { Header = "过程…", Icon = Icons.View("function", Tokens.IconSize, Palette.Muted) };
        newProcedureItem.Click += (_, _) => _ = CreateRoutineInteractiveAsync(null, procedure: true);
        var newTriggerItem = new MenuItem { Header = "触发器…", Icon = Icons.View("trigger", Tokens.IconSize, Palette.Muted) };
        newTriggerItem.Click += (_, _) => _ = CreateTriggerInteractiveAsync();
        var newButton = new Button
        {
            Classes = { "icon" },
            Content = IconWithCorner("plus", "chevron-down", Palette.Muted, 6),
            Flyout = new MenuFlyout
            {
                Items =
                {
                    newItem,
                    newQueryItem,
                    new Separator(),
                    newTableItem,
                    newViewItem,
                    newSequenceItem,
                    newFunctionItem,
                    newProcedureItem,
                    newTriggerItem,
                    newDatabaseItem,
                    newSchemaItem,
                },
            },
        };
        ToolTip.SetTip(newButton, "新建");

        var tools = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = Tokens.GroupGap,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                newButton,
                DatabasePropertiesButton(),
                Separator(),
                IconButton("refresh", "重新载入结构", async () =>
                {
                    if (_session is not null)
                    {
                        await _tree.LoadAsync(_session, _connectionName, SavedConnections(), _hiddenSchemas, hidden => _ = ApplyHiddenSchemasAsync(hidden));
                        SyncTreeConnectionStates();
                    }
                }, Palette.Text),
                IconButton("chevron-up", "全部折叠", () =>
                {
                    _tree.CollapseAll();
                    return Task.CompletedTask;
                }, Palette.Text),
                Separator(),
                IconButton("terminal", "新建查询控制台", () =>
                {
                    AddQueryTab();
                    return Task.CompletedTask;
                }, Palette.Text),
                IconButton("table", "新建表", () =>
                {
                    _ = CreateTableInteractiveAsync();
                    return Task.CompletedTask;
                }, Palette.Text),
                ddl,
                IconButton("chevron-right", "在查询控制台中打开", () =>
                {
                    AddQueryTab();
                    if (_tree.SelectedObject is { } reference)
                    {
                        GenerateSelect(reference);
                    }
                    else
                    {
                        SetStatus("已新建查询页");
                    }

                    return Task.CompletedTask;
                }, Palette.Text),
                Separator(),
                BuildViewOptionsButton(),
            },
        };

        var toolsRow = new Border
        {
            Height = 34,
            Padding = new Thickness(Tokens.GroupGap, 0),
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Child = tools,
        };
        DockPanel.SetDock(toolsRow, Dock.Top);
        panel.Children.Add(toolsRow);

        var filterRow = BuildTreeFilterRow();
        DockPanel.SetDock(filterRow, Dock.Top);
        panel.Children.Add(filterRow);

        // ListBox 自带滚动视口；不再套外层 ScrollViewer，避免视口高度无界导致虚拟化面板 realize 不到行。
        var treeHost = _tree.View;
        var emptyState = BuildEmptyStatePanel();
        var leftHost = new AvaloniaGrid { Children = { treeHost, emptyState } };
        panel.Children.Add(leftHost);
        RefreshEmptyStateVisibility();

        return new Border
        {
            Background = Palette.Surface,
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(0, 0, 1, 0),
            Child = panel
        };
    }

    private Button DatabasePropertiesButton()
    {
        var button = new Button
        {
            Classes = { "icon" },
            // DataGrip 工具条图标均为单色字形，不叠角标；属性入口含义由 ToolTip 表达。
            Content = Icons.View("database", Tokens.Icon, Palette.Text),
        };
        ToolTip.SetTip(button, "数据源属性");
        button.Click += async (_, _) => await EditCurrentConnectionAsync();
        return button;
    }

    private static Control IconWithCorner(string icon, string corner, IBrush cornerBrush, double cornerSize)
    {
        var grid = new Avalonia.Controls.Grid { Width = Tokens.Icon, Height = Tokens.Icon };
        grid.Children.Add(Icons.View(icon, Tokens.Icon, Palette.Text));
        var badge = Icons.View(corner, cornerSize, cornerBrush);
        badge.HorizontalAlignment = HorizontalAlignment.Right;
        badge.VerticalAlignment = VerticalAlignment.Bottom;
        badge.Margin = new Thickness(0, 0, -1, -1);
        grid.Children.Add(badge);
        return grid;
    }

    private Control BuildWorkArea()
    {
        ApplyEditorSettings();
        _editor.ShowLineNumbers = _settings.ShowLineNumbers;
        _editor.Background = Palette.Background;
        _editor.Padding = new Thickness(6, 6, 0, 6);
        EditorGutterStyle.Attach(_editor);

        // 当前行高亮与行号配色跟着主题走（画刷由 EditorGutterStyle 统一出口挂载）
        _editor.Options.HighlightCurrentLine = true;
        _editor.TextArea.TextView.CurrentLineBorder = new Pen(Palette.Border, 1);
        _editor.TextChanged += (_, _) =>
        {
            _lastEdit = (_activeQuery, _editor.TextArea.Caret.Offset);
            _selectionPath.Clear();
            RefreshBookmarks();
            _colorizer.Refresh(_editor.Text ?? string.Empty);
            _editor.TextArea.TextView.InvalidateVisual();
            _outlineTimer.Stop();
            _outlineTimer.Start();

            // 文本一变，旧诊断立即作废；随即排一次新的检查（结构没就绪也要跑，好把旧标记清掉）
            _checkTimer.Stop();
            if (_schema.TableCount > 0)
            {
                _checkTimer.Start();
            }
            else
            {
                _overlay.Clear();
            }
        };

        var tabs = BuildEditorTabs();

        var toolbar = BuildEditorToolbar();
        _findBar = BuildFindBar();
        var queryDoc = new DockPanel();
        DockPanel.SetDock(toolbar, Dock.Top);
        queryDoc.Children.Add(toolbar);
        DockPanel.SetDock(_findBar, Dock.Top);
        queryDoc.Children.Add(_findBar);
        queryDoc.Children.Add(_editor);
        _queryDoc = queryDoc;
        _docHost.Children.Add(_queryDoc);

        // 页签全关掉后的空态：说明 + 一个新建入口，不摆一个关不掉的假页签
        _emptyNew = new Button
        {
            Content = Ui.T("New Query"),
            HorizontalAlignment = HorizontalAlignment.Center,
            MinWidth = 96,
        };
        _emptyNew.Click += (_, _) => AddQueryTab();
        _emptyTitle = new TextBlock
        {
            Text = Ui.T("Empty State Title"),
            FontSize = 13,
            Foreground = Palette.Muted,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        _emptyHint = new TextBlock
        {
            Text = Ui.T("Empty State Hint"),
            FontSize = 12,
            Foreground = Palette.Faint,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        _emptyDoc = new StackPanel
        {
            Spacing = Tokens.SectionGap,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            IsVisible = false,
            Children =
            {
                _emptyTitle,
                _emptyHint,
                _emptyNew,
            },
        };
        _docHost.Children.Add(_emptyDoc);

        var work = new DockPanel();
        DockPanel.SetDock(tabs, Dock.Top);
        work.Children.Add(tabs);
        work.Children.Add(_docHost);

        _resultSplitter = SplitterStyles.ApplyResultSplitter(new GridSplitter
        {
            ResizeDirection = GridResizeDirection.Rows,
            HorizontalAlignment = HorizontalAlignment.Stretch
        });
        _resultSplitter.DragCompleted += (_, _) =>
        {
            if (_workGrid is not null && _workGrid.RowDefinitions[2].ActualHeight > 60)
            {
                _resultHeight = _workGrid.RowDefinitions[2].ActualHeight;
            }
        };

        _resultPanel = BuildResultPanel();

        var grid = new AvaloniaGrid
        {
            RowDefinitions = new RowDefinitions("*,4,320"),
            Children = { work, _resultSplitter, _resultPanel }
        };
        AvaloniaGrid.SetRow(work, 0);
        AvaloniaGrid.SetRow(_resultSplitter, 1);
        AvaloniaGrid.SetRow(_resultPanel, 2);
        _workGrid = grid;

        return grid;
    }

    private static TextBlock TabLabel(string text) => new()
    {
        Text = text,
        FontSize = 12,
        VerticalAlignment = VerticalAlignment.Center,
    };

    private Button RunButton()
    {
        var button = new Button
        {
            Classes = { "icon" },
            Content = Icons.Solid("play", Tokens.Icon, Palette.Run),
        };
        ToolTip.SetTip(button, "执行光标处语句或选中内容（F5 / Ctrl+Enter）");
        button.Click += async (_, _) => await ExecuteAsync();
        _runButton = button;
        return button;
    }

    /// <summary>工具栏的动作区：只列连接级动作，末尾给管理入口。</summary>
    private Button BuildActionsButton()
    {
        var button = new Button
        {
            Classes = { "icon" },
            Content = Icons.View("flash", Tokens.Icon, Palette.Muted),
        };
        ToolTip.SetTip(button, "自定义动作");
        var flyout = new MenuFlyout();
        flyout.Opening += (_, _) =>
        {
            flyout.Items.Clear();
            var actions = DataSurf.Core.Actions.CustomActionStore.Default.List()
                .Where(static action => action.Scope == "connection")
                .ToArray();
            foreach (var action in actions)
            {
                var item = new MenuItem { Header = action.Name };
                var captured = action;
                item.Click += (_, _) => _ = RunActionAsync(captured, null);
                flyout.Items.Add(item);
            }

            if (actions.Length == 0)
            {
                flyout.Items.Add(new MenuItem { Header = "暂无连接级动作", IsEnabled = false });
            }

            flyout.Items.Add(new Separator());
            var manage = new MenuItem { Header = "管理动作…" };
            manage.Click += (_, _) => DebugShowActions().Show(this);
            flyout.Items.Add(manage);
        };
        button.Flyout = flyout;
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
        AutomationProperties.SetName(button, tooltip);
        button.Click += async (_, _) => await onClick();
        return button;
    }

    private static Button IconTextButton(string icon, string text, string tooltip, Func<Task> onClick, bool primary = false)
    {
        var content = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = Tokens.IconTextGap,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                Icons.View(icon, Tokens.IconSize, primary ? Palette.Accent : Palette.Text),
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
        };
        if (primary)
        {
            button.Classes.Add("run");
        }

        ToolTip.SetTip(button, tooltip);
        AutomationProperties.SetName(button, tooltip);
        button.Click += async (_, _) => await onClick();
        return button;
    }

    private static Control Separator() => new Border
    {
        Width = 1,
        Height = 16,
        Margin = new Thickness(Tokens.IconTextGap, 0),
        Background = Palette.Border,
        VerticalAlignment = VerticalAlignment.Center
    };
}
