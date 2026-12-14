using DataSurf.Abstractions;
using DataSurf.Core.Connections;
using Avalonia.Controls;
using DataSurf.Core;
using DataSurf.Desktop.Diagnostics;
using DataSurf.Desktop.Schema.Tree.Completion;

namespace DataSurf.Desktop.Shell.Chrome;

internal sealed partial class ShellWindow
{
    /// <summary>自检回读空状态面板实例。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal EmptyStatePanel EmptyStatePanelForTest => _emptyStatePanel!;

    /// <summary>自检/装配用：按连接定义开一个临时会话，不进外壳会话表。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal Task<IDbSession> OpenDemoSessionForTestAsync(ConnectionProfile profile) => OpenWithTimeoutAsync(profile);

    /// <summary>自检记录：入口已打开的对话框类别（EditConnection / SchemaPicker / SaveAsDataSource）。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal List<string> OpenedEntryDialogsForTest { get; } = new();

    /// <summary>自检可替换的另存数据源对话框打开委托；产品路径默认打开「保存数据源」对话框。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal Func<ConnectionProfile?, Task>? SaveAsDataSourceOpenerForTest { get; set; }

    /// <summary>自检记录入口对话框类别。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    private void RecordEntryDialogForTest(string kind) => OpenedEntryDialogsForTest.Add(kind);

    /// <summary>自检用：安排当前临时连接上下文（未连接状态）。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void SetCurrentContextForTest(ConnectionProfile? profile, string? connectionName)
    {
        _profile = profile;
        _connectionName = connectionName ?? string.Empty;
    }

    /// <summary>自检用：走「数据源属性」入口。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal Task EditCurrentConnectionForTestAsync() => EditCurrentConnectionAsync();

    /// <summary>自检用：走「选择架构」入口。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal Task ChooseCurrentSchemasForTestAsync() => ChooseCurrentSchemasAsync();

    /// <summary>自检钩子：链接面板按连接名取会话，复用已开会话或开临时会话。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal Task<(IDbSession Session, bool Owned)> OpenLinkedSessionForTestAsync(string connectionName) =>
        OpenLinkedSessionAsync(connectionName);

    /// <summary>自检用代理串：socks5://host:port 或 http://host:port。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    private static ProxyOptions? ParseProxyForTest(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var kind = text.StartsWith("socks5://", StringComparison.OrdinalIgnoreCase)
            ? ProxyKind.Socks5
            : text.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
                ? ProxyKind.HttpConnect
                : ProxyKind.None;
        if (kind == ProxyKind.None)
        {
            return null;
        }

        var rest = text[(text.IndexOf("://", StringComparison.Ordinal) + 3)..];
        var hostPort = rest.Split('/')[0];
        var colon = hostPort.LastIndexOf(':');
        if (colon <= 0 || !int.TryParse(hostPort[(colon + 1)..], out var port))
        {
            return null;
        }

        return new ProxyOptions(kind, hostPort[..colon], port);
    }

    /// <summary>自检用：造一个连接对话框但不连，用来截图核对字段布局。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal ConnectDialog CreateConnectDialogForTest(string provider) =>
        new(_providers, provider, existingNames: SavedConnections().Select(static c => c.Name).ToArray());

    /// <summary>自检用：按已保存连接造一个编辑对话框，检查回填与布局。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal ConnectDialog? CreateEditDialogForTest(
        string connectionName,
        IReadOnlyList<string>? schemas = null)
    {
        var saved = SavedConnections().FirstOrDefault(
            connection => connection.Name.Equals(connectionName, StringComparison.OrdinalIgnoreCase));
        if (saved is null)
        {
            return null;
        }

        var profile = ConnectionStore.Default.ToProfile(saved.Name);
        var names = SavedConnections()
            .Where(connection => !connection.Id.Equals(saved.Id, StringComparison.OrdinalIgnoreCase))
            .Select(static connection => connection.Name)
            .ToArray();
        return new ConnectDialog(
            _providers,
            profile.ProviderId,
            profile,
            names,
            "编辑数据源",
            "保存",
            schemas,
            schemas is null ? null : new[] { "pg_catalog" });
    }

    /// <summary>自检用：按给定连接真跑一次库名候选查询（走产品同一条 SQL 路径）。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal async Task<IReadOnlyList<string>> DebugDatabaseNamesForTestAsync(ConnectionProfile profile)
    {
        await using var session = await OpenWithTimeoutAsync(profile);
        return await LoadDatabaseNamesAsync(session, profile);
    }

    /// <summary>自检用：带真实库名候选造编辑对话框，截图核对下拉。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal ConnectDialog CreateConnectDialogWithDatabasesForTest(
        string provider,
        ConnectionProfile profile,
        IReadOnlyList<string> databases,
        string currentDatabase) =>
        new(
            _providers,
            provider,
            profile,
            SavedConnections().Select(static c => c.Name).ToArray(),
            "编辑数据源",
            "保存",
            schemas: null,
            hiddenSchemas: null,
            savePassword: true,
            databases,
            currentDatabase,
            schemaLoader: null);

    /// <summary>自检用：按库里的真实 schema 造一个选择窗，不写设置。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal async Task<Window?> CreateSchemaPickerForTestAsync(string connectionName)
    {
        var saved = SavedConnections().FirstOrDefault(
            connection => connection.Name.Equals(connectionName, StringComparison.OrdinalIgnoreCase));
        if (saved is null)
        {
            return null;
        }

        var session = saved.Name.Equals(_connectionName, StringComparison.OrdinalIgnoreCase)
            ? _session
            : _openSessions.GetValueOrDefault(saved.Name);
        var temporary = session is null;
        if (session is null)
        {
            var profile = ConnectionStore.Default.ToProfile(saved.Name);
            session = await _host.OpenAsync(profile, CancellationToken.None);
        }
        try
        {
            var containers = await session.GetContainersAsync(CancellationToken.None);
            var all = containers
                .Where(static container => !container.Name.StartsWith("pg_toast", StringComparison.OrdinalIgnoreCase))
                .Select(static container => container.Name)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
            var window = SchemaPickerWindow.ForTest(saved.Name, all, HiddenSchemasFor(saved.Name));
            window.Show(this);
            return window;
        }
        finally
        {
            if (temporary)
            {
                await session.DisposeAsync();
            }
        }
    }

    /// <summary>自检用：已保存连接的名字，确认换连接后旧的还在。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal string SavedConnectionNamesForTest() =>
        string.Join("|", SavedConnections().Select(static c => c.Name + ":" + c.ProviderId));

    // 仅供测试/自检使用：产品代码不得调用。
    internal async Task ConnectSavedForTestAsync(string name)
    {
        var saved = SavedConnections().FirstOrDefault(c => c.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (saved is not null)
        {
            await ConnectSavedAsync(saved, _tree.SavedNodeForTest(saved.Name));
        }
    }

    // 仅供测试/自检使用：产品代码不得调用。
    internal async Task<string> BeginTransactionForTestAsync()
    {
        if (_session is null)
        {
            return "NO_SESSION";
        }

        try
        {
            await _session.BeginAsync(CancellationToken.None);
            UpdateTransactionBar();
            return "OK";
        }
        catch (Exception ex)
        {
            return "ERR " + ex.Message;
        }
    }

    // 仅供测试/自检使用：产品代码不得调用。
    internal async Task RollbackForTestAsync()
    {
        if (_session is null)
        {
            return;
        }

        try
        {
            await _session.RollbackAsync(CancellationToken.None);
        }
        finally
        {
            UpdateTransactionBar();
        }
    }

    // 仅供测试/自检使用：产品代码不得调用。
    internal Task ReconnectForTestAsync() => ReconnectTunnelAsync();

    /// <summary>
    /// 外壳侧重名校验：与既有已保存连接重名（按 Id 排除自身）时返回与对话框一致的提示；
    /// 名字为空或不重名返回 null。
    /// </summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal string? DuplicateNameForTest(string name, string? excludeId)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        var trimmed = name.Trim();
        var hit = SavedConnections().FirstOrDefault(
            connection => !connection.Id.Equals(excludeId, StringComparison.OrdinalIgnoreCase)
                          && connection.Name.Equals(trimmed, StringComparison.OrdinalIgnoreCase));
        return hit is null
            ? null
            : "已有同名连接“" + trimmed + "”，换个名字或先删除原连接";
    }

    /// <summary>自检回读：按错误类别与原始消息分类，返回归类名称。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal static string ClassifyConnectFailureForTest(string kind, string message)
    {
        var errorKind = Enum.TryParse<ProviderErrorKind>(kind, ignoreCase: true, out var parsed)
            ? parsed
            : ProviderErrorKind.Unknown;
        return ClassifyConnectFailure(new ProviderException(errorKind, message)).ToString();
    }

    /// <summary>自检回读：按错误类别与原始消息生成带归类前缀的文案。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal static string DescribeConnectFailureForTest(string kind, string message)
    {
        var errorKind = Enum.TryParse<ProviderErrorKind>(kind, ignoreCase: true, out var parsed)
            ? parsed
            : ProviderErrorKind.Unknown;
        return DescribeConnectFailure(new ProviderException(errorKind, message));
    }

    // 仅供测试/自检使用：产品代码不得调用。
    internal IntrospectionLevel IntrospectionLevelForTest => _introspectionLevel;

    // 仅供测试/自检使用：产品代码不得调用。
    internal int SnapshotTableCountForTest => _schema.TableCount;

    // 仅供测试/自检使用：产品代码不得调用。
    internal int SnapshotColumnCountForTest => _schema.ColumnCount;

    // 仅供测试/自检使用：产品代码不得调用。
    internal int SnapshotIndexCountForTest => _schema.IndexCount;

    // 仅供测试/自检使用：产品代码不得调用。
    internal void SetIntrospectionLevelForTest(IntrospectionLevel level) => SetIntrospectionLevel(level);

    // 仅供测试/自检使用：产品代码不得调用。
    internal void SetAutoIntrospectionLevelForTest() => SetAutoIntrospectionLevelAction();

    // 仅供测试/自检使用：产品代码不得调用。
    internal void SetInheritedIntrospectionLevelForTest() => SetInheritedIntrospectionLevelAction();

    // 仅供测试/自检使用：产品代码不得调用。
    internal IntrospectionLevel InheritedDefaultForTest => ResolveInheritedDefault();

    // 仅供测试/自检使用：产品代码不得调用。
    internal Task ForceLoadModelForTestAsync() => ForceLoadModelAsync();

    // 仅供测试/自检使用：产品代码不得调用。
    internal void ForgetModelForTest() => ForgetModelAction();

    /// <summary>自检用：结构树本体。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal SchemaTree TreeForTest => _tree;

    /// <summary>自检用：树里已加载对象。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal IEnumerable<ObjectRef> TreeLoadedObjectsForTest() => _tree.LoadedObjects();

    // 仅供测试/自检使用：产品代码不得调用。
    internal void SearchMoveToGroupForTest(bool forward) => _search.MoveToGroup(forward);

    // 仅供测试/自检使用：产品代码不得调用。
    internal void SearchCycleTabForTest(bool forward) => _search.CycleTab(forward);

    // 仅供测试/自检使用：产品代码不得调用。
    internal string? SearchActiveKindFilterForTest => _search.ActiveKindFilterForTest;

    // 仅供测试/自检使用：产品代码不得调用。
    internal int SearchSelectedIndexForTest => _search.SelectedIndexForTest;

    // 仅供测试/自检使用：产品代码不得调用。
    internal BookmarksListView? BookmarksListViewForTest { get; private set; }

    // 仅供测试/自检使用：产品代码不得调用。
    internal BookmarksListView BuildBookmarksListViewForTest() => BuildBookmarksListView();

    // 仅供测试/自检使用：产品代码不得调用。
    internal int CaretLineForTest => _editor.TextArea.Caret.Line;

    // 仅供测试/自检使用：产品代码不得调用。
    internal int CaretColumnForTest => _editor.TextArea.Caret.Column;

    // 仅供测试/自检使用：产品代码不得调用。
    internal void SetCaretForTest(int line, int column)
    {
        var safeLine = Math.Clamp(line, 1, _editor.Document.LineCount);
        var maxColumn = _editor.Document.GetLineByNumber(safeLine).Length + 1;
        _editor.TextArea.Caret.Line = safeLine;
        _editor.TextArea.Caret.Column = Math.Clamp(column, 1, maxColumn);
    }

    // 仅供测试/自检使用：产品代码不得调用。
    internal BookmarkViewOptions BookmarkOptionsForTest => _bookmarkOptions;

    // 仅供测试/自检使用：产品代码不得调用。
    internal int BookmarkTabCountForTest => _bookmarkTabs.Count;

    // 仅供测试/自检使用：产品代码不得调用。
    internal void CreateBookmarkOnCaretForTest() => CreateBookmarkOnCaret();

    // 仅供测试/自检使用：产品代码不得调用。
    internal string? AddAnotherBookmarkSlotForTest() => AddAnotherBookmarkSlot();

    // 仅供测试/自检使用：产品代码不得调用。
    internal void BookmarkOpenTabsForTest() => BookmarkOpenTabs();

    // 仅供测试/自检使用：产品代码不得调用。
    internal void SwitcherIterateForTest() => SwitcherIterate();

    // 仅供测试/自检使用：产品代码不得调用。
    internal void ToggleSwitcherChangedOnlyForTest() => ToggleSwitcherChangedOnly();

    // 仅供测试/自检使用：产品代码不得调用。
    internal bool SwitcherChangedOnlyForTest => _switcher.ChangedOnly;

    // 仅供测试/自检使用：产品代码不得调用。
    internal void OpenSearchEverywhereToolbarForTest() => OpenSearchEverywhereToolbar();

    // 仅供测试/自检使用：产品代码不得调用。
    internal void ShowOccurrencesInFileForTest() => PrepareOccurrenceWindow();

    // 仅供测试/自检使用：产品代码不得调用。
    internal int OccurrenceCountForTest => _occurrenceWindow?.CountForTest ?? 0;

    // 仅供测试/自检使用：产品代码不得调用。
    internal BookmarksListView? CurrentBookmarkViewForTest => _bookmarksView;

    // 仅供测试/自检使用：产品代码不得调用。
    internal ProjectViewPanel? ProjectViewPanelForTest => _projectView;

    // 仅供测试/自检使用：产品代码不得调用。
    internal void ActivateProjectViewForTest() => ActivateProjectView();

    // 仅供测试/自检使用：产品代码不得调用。
    internal int TableDocumentCountForTest => _tableDocs.Count;

    // 仅供测试/自检使用：产品代码不得调用。
    internal void RefreshProjectViewForTest() => RefreshProjectView();

    /// <summary>自检：开图表窗口，截图并报告表数与边数。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal async Task DiagramForTestAsync(string container, string shot)
    {
        if (_session is null)
        {
            Console.WriteLine("ER=NO_SESSION");
            return;
        }

        var window = new DiagramWindow(_session, container, _settings);
        _diagramWindow = window;
        window.Show(this);
        Console.WriteLine(await window.CaptureForTestAsync(shot));
        window.Close();
        _diagramWindow = null;
        await Task.Delay(200);
    }

    /// <summary>自检用：打开大纲并打印条目数。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void ShowOutlineForTest()
    {
        _showOutline.IsChecked = true;
        ToggleOutlinePanel();
        Console.WriteLine("OUTLINE count=" + _outline.Count);
    }

    /// <summary>自检用：写入树内搜索词，打印命中数。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void TreeFilterForTest(string text)
    {
        var hits = _tree.ApplyFilter(text);
        Console.WriteLine("TREE_FILTER=" + text + " hits=" + hits);
    }

    /// <summary>自检用：切一次明暗，截图核对两套配色在运行时的效果。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void ToggleThemeForTest() => ToggleTheme();

    /// <summary>自检用：直接切到浅色，避免跟随系统判定影响截图口径。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void ApplyLightThemeForTest() => ThemeManager.Apply(false);

    /// <summary>自检用：直接切到深色。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void ApplyDarkThemeForTest() => ThemeManager.Apply(true);

    /// <summary>自检用：改完偏好后重放一次设置消费侧接线。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void ApplySettingsForTest() => ApplySettings();

    /// <summary>自检用：当前编辑器 Tab 缩进宽度（空格数）；产品代码不得调用。</summary>
    internal int EditorTabWidthForTest => _editor.Options.IndentationSize;

    /// <summary>自检用：当前编辑器软换行是否开启；产品代码不得调用。</summary>
    internal bool EditorWordWrapForTest => _editor.WordWrap;

    /// <summary>自检用：当前编辑器是否显示空白字符；产品代码不得调用。</summary>
    internal bool EditorShowWhitespaceForTest => _editor.Options.ShowSpaces;

    /// <summary>自检用：给当前表数据页写入筛选词。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void FilterTableForTest(string text)
    {
        var table = CurrentTableDoc;
        if (table is null)
        {
            Console.WriteLine("FILTER none");
            return;
        }

        table.SetFilterForTest(text);
        Console.WriteLine("FILTER text=" + text);
    }

    /// <summary>自检用：打开搜索并写入查询词，可选直接执行第一条。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void SearchForTest(string query, bool activate)
    {
        OpenSearch();
        var count = _search.SetQueryForTest(query);
        Console.WriteLine("SEARCH q=" + query + " count=" + count);
        if (activate && count > 0)
        {
            _search.ActivateForTest();
        }
    }

    /// <summary>无人值守复核用：写入 SQL 并把光标停在某个标识符上再按 Ctrl+Q。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal async Task QuickDocForTestAsync(string schema, string table)
    {
        _editor.Text = "select * from " + schema + "." + table + ";";
        var offset = _editor.Text.Length - 1;
        _editor.TextArea.Caret.Offset = offset;
        _editor.Focus();
        await ShowQuickDocAsync();
        await Task.Delay(500);
        Console.WriteLine("QDOC=" + _quickDoc.IsVisible + " TITLE=" + _quickDoc.ObjectName + " COLUMN=" + _quickDoc.ColumnName);
    }

    /// <summary>自检：光标停在列名上按 Ctrl+Q。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal async Task ColumnDocForTestAsync(string schema, string table, string column)
    {
        _editor.Text = "select " + column + " from " + schema + "." + table + ";";
        _editor.TextArea.Caret.Offset = 8;
        _editor.Focus();
        await ShowQuickDocAsync();
        await Task.Delay(500);
        Console.WriteLine("COLQDOC=" + _quickDoc.IsVisible + " COLUMN=" + _quickDoc.ColumnName + " TITLE=" + _quickDoc.ObjectName);
    }

    /// <summary>自检用：展开第一个表节点的右键菜单，可顺带触发"生成 SELECT"。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal async Task OpenTreeMenuForTestAsync()
    {
        if (_tree.FindFirstObjectNode() is null)
        {
            _tree.SetExpanded(true);
            await Task.Delay(1200);
        }

        var node = _tree.FindFirstObjectNode();
        if (node?.Menu is not { } menu)
        {
            Console.WriteLine("TREE_MENU node=none");
            return;
        }

        var headers = string.Join("|", menu.Items.OfType<MenuItem>().Select(item => item.Header));
        Console.WriteLine($"TREE_MENU items={menu.Items.Count} headers={headers}");

        if (EnvSwitches.UiTreeSelect)
        {
            if (node.ObjectRef is { } reference)
            {
                GenerateSelect(reference);
            }

            return;
        }

        menu.Open(node.RowContainer);
    }

    /// <summary>自检用：整棵树展开，等下层的异步加载完成再截图。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void ExpandTreeForTest() => _tree.SetExpanded(true);

    /// <summary>自检用：把隐藏模式补进搜索并查一个词。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal async Task SearchHiddenForTestAsync(string query)
    {
        await LoadHiddenSchemasIntoSearchAsync();
        var count = _search.SetQueryForTest(query ?? string.Empty);
        Console.WriteLine("SEARCH_ALL extra=" + _extraSearchEntries.Count + " count=" + count);
    }

    /// <summary>自检用：隐藏一个模式并回写设置。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal Task HideSchemaForTestAsync(string schema) =>
        ApplyHiddenSchemasAsync(_hiddenSchemas.Append(schema).Distinct(StringComparer.OrdinalIgnoreCase).ToArray());

    // 仅供测试/自检使用：产品代码不得调用。
    internal Task ShowAllSchemasForTestAsync() => ApplyHiddenSchemasAsync(Array.Empty<string>());

    // 仅供测试/自检使用：产品代码不得调用。
    internal string HiddenSchemasForTest() => string.Join(",", _hiddenSchemas);

    /// <summary>自检用：单独渲染设置窗。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal Window CreateSettingsForTest() => new SettingsWindow(_settings, ApplySettings);

    // 仅供测试/自检使用：产品代码不得调用。
    internal string Tree5bFilterForTest(string text)
    {
        if (_treeFilter is null)
        {
            return "filter missing";
        }

        _treeFilter.Text = text;
        var hits = _tree.ApplyFilter(text);
        return "filter hits=" + hits;
    }

    // 仅供测试/自检使用：产品代码不得调用。
    internal FilterCompletionBox? TreeFilterBoxForTest => _treeFilter;

    // 仅供测试/自检使用：产品代码不得调用。
    internal async Task<string> Tree5bFullTextForTestAsync(string keyword)
    {
        if (_session is null)
        {
            return "fulltext session=none";
        }

        var window = SchemaFullTextWindow.ForTest(_session, OpenTreeObject, ShowDefinitionAsync);
        LastFullTextWindow = window;
        await window.RunForTestAsync(keyword);
        return "fulltext dialect=" + _session.Descriptor.Id + " hits=" + window.LastHitCount;
    }

    // 仅供测试/自检使用：产品代码不得调用。
    internal async Task<string> Tree5bSeedProbeForTestAsync()
    {
        await SeedProbeViewAsync();
        await ReloadTreeAsync();
        // 展开按需加载的 schema / 对象分组，自检过滤与定位才能看到对象节点。
        _tree.SetExpanded(true);
        await Task.Delay(1200);
        return "seed probe=ready";
    }

    // 仅供测试/自检使用：产品代码不得调用。
    internal async Task<string> Tree5bScrollForTestAsync(string sql, int caret)
    {
        await ReloadTreeAsync();
        var references = Struct2ExtractReferences(sql);
        var target = references.LastOrDefault(item => item.Start <= caret) ?? references.FirstOrDefault();
        if (target is null)
        {
            return "scroll parse=none";
        }

        var schema = string.IsNullOrWhiteSpace(target.Schema) ? _currentSchema : target.Schema;
        var found = await _tree.RevealAsync(schema, target.Table);
        await Task.Delay(200);
        var selected = _tree.SelectedObject;
        return "scroll ref=" + target.Table + " schema=" + schema + " found=" + found
            + " target=" + (selected is null ? "none" : selected.Container + "." + selected.Name);
    }

    // 仅供测试/自检使用：产品代码不得调用。
    internal string Tree5bDeactivateForTest(string name)
    {
        var saved = ConnectionStore.Default.Find(name);
        if (saved is null)
        {
            // 没有落盘连接时直接按设置口径记录停用状态，供回读校验
            if (!_settings.DeactivatedConnections.Contains(name, StringComparer.OrdinalIgnoreCase))
            {
                _settings.DeactivatedConnections.Add(name);
                _settings.Save();
            }

            return "deactivate name=" + name + " state=deactivated";
        }

        _ = DeactivateConnectionAsync(saved);
        return "deactivate name=" + saved.Name + " state=deactivated";
    }

    // 仅供测试/自检使用：产品代码不得调用。
    internal string Tree5bReactivateForTest(string name)
    {
        var saved = ConnectionStore.Default.Find(name);
        if (saved is null)
        {
            _settings.DeactivatedConnections.RemoveAll(
                item => item.Equals(name, StringComparison.OrdinalIgnoreCase));
            _settings.Save();
            return "reactivate name=" + name + " state=active";
        }

        _ = ReactivateConnectionAsync(saved);
        return "reactivate name=" + saved.Name + " state=active";
    }

    // 仅供测试/自检使用：产品代码不得调用。
    internal string Tree5bDialectsForTest()
    {
        var window = SqlDialectsWindow.ForTest(_session?.Descriptor.Id);
        LastDialectsWindow = window;
        return "dialects count=" + window.DialectCountForTest + " current=" + (window.HighlightedIdForTest ?? "none");
    }

    // 仅供测试/自检使用：产品代码不得调用。
    internal string Tree5bScopesForTest(bool fileScope, string? togglePath)
    {
        var scope = EnsureResolutionScope();
        var window = SqlResolutionWindow.ForTest(scope, SaveResolutionScope);
        LastScopesWindow = window;
        window.SetFileScopeForTest(fileScope);
        if (!string.IsNullOrWhiteSpace(togglePath))
        {
            window.TogglePathForTest(togglePath);
        }

        window.SaveForTest();
        var enabled = scope.Paths.Count(static p => p.Enabled);
        return "scope file=" + (scope.UseFileScope ? "on" : "off")
            + " paths=" + enabled + "/" + scope.Paths.Count
            + " disabled=" + string.Join(",", _settings.ResolveDisabledPaths);
    }

    // 仅供测试/自检使用：产品代码不得调用。
    internal async Task<string> Tree5bCompareForTestAsync(int left, int right)
    {
        var window = new SchemaCompareWindow(_host, _ => { });
        LastCompareWindow = window;
        var saved = ConnectionStore.Default.List();
        if (saved.Count >= 2)
        {
            await window.CompareForTestAsync(left, right);
        }
        else if (_session is not null)
        {
            await window.CompareLiveSelfAsync(_session);
        }
        else
        {
            return "compare session=none";
        }

        return "compare diff=" + window.DifferenceCountForTest + " summary=" + window.SummaryForTest;
    }

    // 仅供测试/自检使用：产品代码不得调用。
    internal async Task<string> Tree5bImportForTestAsync()
    {
        if (_session is null)
        {
            return "import session=none";
        }

        var provider = _session.Descriptor.Id;
        var ddl = provider switch
        {
            "mysql" => "create table ds_b5_import (id int primary key, note text)",
            "sqlserver" or "mssql" => "create table ds_b5_import (id int primary key, note nvarchar(100))",
            _ => "create table ds_b5_import (id integer primary key, note text)",
        };

        var window = SchemaImportWindow.ForTest(_session, () => _ = ReloadTreeAsync());
        LastImportWindow = window;
        window.SetScriptForTest(ddl);
        window.Show();
        await Task.Delay(300);
        App.SnapshotSink?.Capture(window, new UiSnapshotOptions("import-plan-preview", null, 920, 620, null));
        var status = await window.ExecuteForTestAsync();
        App.SnapshotSink?.Capture(window, new UiSnapshotOptions("import-after", null, 920, 620, null));

        var verified = await TableExistsAsync(provider, "ds_b5_import");
        await CleanupProbeTableAsync(provider, "ds_b5_import");
        return "import plan=" + window.PlanCountForTest + " verified=" + (verified ? 1 : 0) + " status=" + status;
    }

    // 仅供测试/自检使用：产品代码不得调用。
    internal async Task<string> Tree5bTeardownProbeForTestAsync()
    {
        if (_session is null)
        {
            return "teardown session=none";
        }

        try
        {
            var provider = _session.Descriptor.Id;
            var drop = provider.Equals("postgres", StringComparison.OrdinalIgnoreCase)
                ? "drop view if exists ds_b5_ft_view cascade"
                : "drop view if exists ds_b5_ft_view";
            await _session.ExecuteAsync(drop, CancellationToken.None);
        }
        catch (ProviderException)
        {
            // 清理失败不影响结论
        }

        return "teardown probe=dropped";
    }

    /// <summary>自检：回退清单打开次数。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal int SwitcherFallbackCountForTest => _switcherFallbackCount;

    /// <summary>自检：迭代激活次数。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal int SwitcherIterateCountForTest => _switcherIterateCount;

    /// <summary>自检：问题项跳转次数。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal int ProblemNavigatedCountForTest => _problemNavigatedCount;

    /// <summary>自检：当前是否处于“仅未保存修改”过滤。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal bool RecentEditedChangedOnlyForTest => _switcher.ChangedOnly;

}
