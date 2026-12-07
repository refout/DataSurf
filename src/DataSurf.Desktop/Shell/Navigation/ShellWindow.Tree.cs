using Avalonia.Controls;
using Avalonia.Platform.Storage;
using DataSurf.Abstractions;
using DataSurf.Core.Catalog;
using DataSurf.Editor;

namespace DataSurf.Desktop.Shell.Chrome;
/// <summary>
/// 结构树、搜索、大纲、快速文档与对象面板协同。
/// </summary>
internal sealed partial class ShellWindow
{
    /// <summary>调试用：打印关键控件的实际高度，确认是谁把高度压掉了。</summary>
    internal void LogLayout()
    {
        var tab = _docTabs.FirstButton;
        Console.WriteLine(
            $"LAYOUT tabStrip={_docTabs.Bounds.Height:F1} tabBtn={tab?.Bounds.Height:F1} tabBtnDesired={tab?.DesiredSize.Height:F1} " +
            $"tx={_txButton.Bounds.Height:F1} txDesired={_txButton.DesiredSize.Height:F1} " +
            $"menu={_menuButton?.Bounds.Height:F1} menuW={_menuButton?.Bounds.Width:F1} menuDesired={_menuButton?.DesiredSize.Height:F1}");
    }

    /// <summary>明暗切换：FluentAvalonia 变体与自有配色一起换，选择落盘。</summary>
    private void ToggleTheme()
    {
        var mode = ThemeManager.Toggle(_settings);
        _themeItem.IsChecked = _settings.ThemeMode.Equals("light", StringComparison.OrdinalIgnoreCase);
        SetStatus("已切换到" + mode + "模式");
        _editor.TextArea.TextView.InvalidateVisual();
        InvalidateVisual();
    }

    /// <summary>打开设置窗；保存后字号、行号与检查开关当场生效。</summary>
    private async void ShowSettings()
    {
        try
        {
            await SettingsWindow.ShowAsync(
                this,
                _settings,
                ApplySettings,
                SavedConnections(),
                saved => _ = EditConnectionAsync(saved),
                () => _ = ShowNewDataSourceWizardAsync());
        }
        catch (Exception ex)
        {
            SetStatus("打开设置失败：" + ex.Message, error: true);
        }
    }

    private static TimeZoneInfo? ResolveTimeZone(string id)
    {
        if (string.IsNullOrEmpty(id))
        {
            return null;
        }

        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(id);
        }
        catch (TimeZoneNotFoundException)
        {
            return null;
        }
        catch (InvalidTimeZoneException)
        {
            return null;
        }
    }

    private void ApplySettings()
    {
        ResultGridView.RowHeight = _settings.GridRowHeight;
        ResultGridView.CellFontSize = _settings.GridFontSize;
        ResultGridView.DisplayTimeZone = ResolveTimeZone(_profile?.TimeZone ?? _settings.TimeZone);
        ResultGridView.DefaultExportFormat = _settings.ExportFormat;
        _grid.ApplyDensity();
        _editor.FontSize = _settings.EditorFontSize;
        _editor.ShowLineNumbers = _settings.ShowLineNumbers;
        EditorGutterStyle.Apply(_editor);
        _themeItem.IsChecked = _settings.ThemeMode.Equals("light", StringComparison.OrdinalIgnoreCase);
        ApplyWindowMaterial();
        ApplyEditorSettings();
        RunDiagnostics(silent: true);
        _editor.TextArea.TextView.InvalidateVisual();
        InvalidateVisual();
    }

    /// <summary>数据库图表：当前 schema 的表与外键画成一张 ER 图。</summary>
    private async Task ShowDiagramAsync()
    {
        if (_session is null)
        {
            SetStatus("尚未连接");
            return;
        }

        var container = _diagramContainer;
        var window = new DiagramWindow(_session, container, _settings);
        window.TableActivated += (schema, table) => _ = OpenTableDocumentAsync(schema, table);
        _diagramWindow = window;
        await window.ShowDialog(this);
        _diagramWindow = null;
    }

    /// <summary>自检：开图表窗口，截图并报告表数与边数。</summary>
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

    /// <summary>窗口重新获得焦点时对一下文件时间戳；有未保存改动就不覆盖。</summary>
    private async Task CheckExternalChangeAsync()
    {
        if (_filePath is null || !File.Exists(_filePath))
        {
            return;
        }

        var stamp = File.GetLastWriteTimeUtc(_filePath);
        if (stamp == _fileStamp)
        {
            return;
        }

        _fileStamp = stamp;
        var current = _editor.Text ?? string.Empty;
        if (!string.Equals(current, _savedText, StringComparison.Ordinal))
        {
            SetStatus("文件已在外部修改；编辑器里有未保存改动，未自动重载", error: true);
            return;
        }

        await LoadFileAsync(_filePath);
        SetStatus("文件已在外部修改，已重新载入");
    }

    private static FilePickerFileType SqlFileType() =>
        new("SQL") { Patterns = new[] { "*.sql" } };

    /// <summary>生产连接：状态栏挂红标，执行前的危险语句由管线拦下。</summary>
    private bool IsProduction =>
        string.Equals(_environment, "production", StringComparison.OrdinalIgnoreCase);

    /// <summary>Redis 不认参数绑定，面板也不该出现。</summary>
    private bool SupportsParameters =>
        _session is not null
        && (_session.Descriptor.Id.Contains("postgres", StringComparison.OrdinalIgnoreCase)
            || _session.Descriptor.Id.Contains("sqlite", StringComparison.OrdinalIgnoreCase));

    /// <summary>大纲开关；打开时按当前文本立刻建一次条目。</summary>
    private void ToggleOutlinePanel()
    {
        if (_showOutline.IsChecked == true)
        {
            _outline.ShowPanel();
            _outline.Update(_editor.Text ?? string.Empty);
        }
        else
        {
            _outline.HidePanel();
        }
    }

    /// <summary>大纲点选：切回编辑器，选中那条语句。</summary>
    private void JumpToStatement(int start, int length)
    {
        ShowQueryEditor();
        var document = _editor.Document;
        var from = Math.Clamp(start, 0, document.TextLength);
        var to = Math.Clamp(start + length, from, document.TextLength);
        _editor.Select(from, to - from);
        _editor.TextArea.Caret.Offset = from;
        _editor.Focus();
        SetStatus("第 " + (document.GetLineByOffset(from).LineNumber) + " 行");
    }

    /// <summary>自检用：打开大纲并打印条目数。</summary>
    internal void ShowOutlineForTest()
    {
        _showOutline.IsChecked = true;
        ToggleOutlinePanel();
        Console.WriteLine("OUTLINE count=" + _outline.Count);
    }

    /// <summary>
    /// 全局搜索的索引：已展开的对象、已开的文档、常用命令。
    /// 没展开的层不进索引，避免为了搜索去拉整库结构。
    /// </summary>
    private void OpenSearch()
    {
        var entries = new List<SearchEntry>();

        foreach (var reference in _tree.LoadedObjects())
        {
            var target = reference;
            entries.Add(new SearchEntry("对象", target.Name, target.Container + " · " + target.Kind, () =>
            {
                if (target.Kind.Equals("table", StringComparison.OrdinalIgnoreCase)
                    || target.Kind.Equals("view", StringComparison.OrdinalIgnoreCase))
                {
                    OpenTable(target.Container, target.Name);
                }
                else
                {
                    ShowDefinition(target);
                }
            }));
        }

        // 之前选过“搜索全部模式”时，把隐藏模式里的对象一并放进候选
        entries.AddRange(_extraSearchEntries);

        if (_hiddenSchemas.Count > 0 && _extraSearchEntries.Count == 0 && _session is not null)
        {
            entries.Add(new SearchEntry(
                "命令",
                "搜索全部模式",
                "包含 " + _hiddenSchemas.Count + " 个已隐藏的模式",
                () => _ = LoadHiddenSchemasIntoSearchAsync()));
        }

        entries.Add(new SearchEntry("文档", "查询编辑器", "编辑器", ShowQueryEditor));
        for (var i = 0; i < _tableDocs.Count; i++)
        {
            var doc = _tableDocs[i];
            entries.Add(new SearchEntry("文档", doc.Key, "表数据", () => ShowDocument(_docOrder.IndexOf(doc))));
        }

        entries.Add(new SearchEntry("命令", "新建查询", "新开一页", () => AddQueryTab()));
        entries.Add(new SearchEntry("命令", "执行", "F5", () => _ = ExecuteAsync()));
        entries.Add(new SearchEntry("命令", "执行脚本", "遇错中断", () => _ = ExecuteScriptAsync()));
        entries.Add(new SearchEntry("命令", "执行计划", "当前语句", () => _ = ExplainAsync()));
        entries.Add(new SearchEntry("命令", "格式化 SQL", "Ctrl+Alt+L", FormatSql));
        entries.Add(new SearchEntry("命令", "复制选中或当前行", "Ctrl+D", DuplicateSelectionOrLine));
        entries.Add(new SearchEntry("命令", "删除当前行", "Ctrl+Shift+K", DeleteCurrentLine));
        entries.Add(new SearchEntry("命令", "上移当前行", "Alt+Up", () => MoveCurrentLine(up: true)));
        entries.Add(new SearchEntry("命令", "下移当前行", "Alt+Down", () => MoveCurrentLine(up: false)));
        entries.Add(new SearchEntry("命令", "切换行注释", "Ctrl+/", ToggleLineComment));
        entries.Add(new SearchEntry("命令", "插入当前时间", "SQL 注释", InsertTimestamp));
        entries.Add(new SearchEntry("命令", "转到编辑器行", "Ctrl+L", () => _ = GoToEditorLineAsync()));
        entries.Add(new SearchEntry("命令", "选中当前语句", "编辑器", SelectCurrentStatement));
        entries.Add(new SearchEntry("命令", "复制当前语句", "编辑器", () => _ = CopyCurrentStatementAsync()));
        entries.Add(new SearchEntry("命令", "关闭其他页", "页签", CloseOtherDocuments));
        entries.Add(new SearchEntry("命令", "关闭全部页", "页签", CloseAllDocuments));
        entries.Add(new SearchEntry("命令", "恢复关闭的查询页", "Ctrl+Shift+T", ReopenClosedDocument));
        entries.Add(new SearchEntry("命令", "导航后退", "Alt+Left", NavigateBack));
        entries.Add(new SearchEntry("命令", "导航前进", "Alt+Right", NavigateForward));
        entries.Add(new SearchEntry("命令", "导航历史", "窗口", ShowNavigationHistory));
        entries.Add(new SearchEntry("命令", "上次编辑位置", "导航", GoToLastEdit));
        entries.Add(new SearchEntry("命令", "切换书签", "F11", ToggleBookmark));
        entries.Add(new SearchEntry("命令", "下一个书签", "Ctrl+F11", () => GoToAdjacentBookmark(true)));
        entries.Add(new SearchEntry("命令", "上一个书签", "Ctrl+Shift+F11", () => GoToAdjacentBookmark(false)));
        entries.Add(new SearchEntry("命令", "书签列表", "窗口", ShowBookmarks));
        entries.Add(new SearchEntry("命令", "重命名页签", "页签", () => _ = RenameCurrentDocumentAsync()));
        entries.Add(new SearchEntry("命令", "页签移到最前", "页签", () => MoveCurrentDocumentToEdge(false)));
        entries.Add(new SearchEntry("命令", "页签移到最后", "页签", () => MoveCurrentDocumentToEdge(true)));
        entries.Add(new SearchEntry("命令", "当前列值分布", "结果", ShowFrequencyWindow));
        entries.Add(new SearchEntry("命令", "转置结果", "结果", ShowTransposeWindow));
        entries.Add(new SearchEntry("命令", "跳到下一个 NULL", "结果", () => ActiveGrid.GoToAdjacentNull(true, false)));
        entries.Add(new SearchEntry("命令", "跳到下一个非 NULL", "结果", () => ActiveGrid.GoToAdjacentNull(true, true)));
        entries.Add(new SearchEntry("命令", "下一个页签", "Ctrl+Tab", () => CycleDocument(1)));
        entries.Add(new SearchEntry("命令", "重命名页签", "页签", () => _ = RenameActiveTabAsync()));
        entries.Add(new SearchEntry("命令", "上一个页签", "Ctrl+Shift+Tab", () => CycleDocument(-1)));
        entries.Add(new SearchEntry("命令", "关闭右侧页签", "页签", CloseDocumentsToRight));
        entries.Add(new SearchEntry("命令", "关闭左侧页签", "页签", CloseDocumentsToLeft));
        entries.Add(new SearchEntry("命令", "关闭未修改页签", "页签", CloseUnmodifiedDocuments));
        entries.Add(new SearchEntry("命令", "固定页签", "页签", TogglePinnedDocument));
        entries.Add(new SearchEntry("命令", "复制页签标题", "页签", () => _ = CopyTabTitleAsync()));
        entries.Add(new SearchEntry("命令", "显示或隐藏行号", "视图", ToggleLineNumbers));
        entries.Add(new SearchEntry("命令", "高亮当前行", "视图", ToggleCurrentLineHighlight));
        entries.Add(new SearchEntry("命令", "复制当前行", "Ctrl+C", () => _ = CopyCurrentLineAsync()));
        entries.Add(new SearchEntry("命令", "切换块注释", "Ctrl+Shift+/", ToggleBlockComment));
        entries.Add(new SearchEntry("命令", "格式化当前语句", "Ctrl+Alt+Shift+L", FormatSelectionOrStatement));
        entries.Add(new SearchEntry("命令", "切换大小写", "Ctrl+Shift+U", ToggleCase));
        entries.Add(new SearchEntry("命令", "合并行", "Ctrl+Shift+J", JoinLines));
        entries.Add(new SearchEntry("命令", "在光标处断行", "文本操作", SplitLine));
        entries.Add(new SearchEntry("命令", "查找", "Ctrl+F", () => ShowFind(replace: false)));
        entries.Add(new SearchEntry("命令", "替换", "Ctrl+H", () => ShowFind(replace: true)));
        entries.Add(new SearchEntry("命令", "查找下一个", "F3", () => FindNext(forward: true)));
        entries.Add(new SearchEntry("命令", "查找上一个", "Shift+F3", () => FindNext(forward: false)));
        entries.Add(new SearchEntry("命令", "转 snake_case", "文本操作", ToSnakeCase));
        entries.Add(new SearchEntry("命令", "转 camelCase", "文本操作", ToCamelCase));
        entries.Add(new SearchEntry("命令", "转 UPPER_SNAKE", "文本操作", ToUpperSnakeCase));
        entries.Add(new SearchEntry("命令", "转义 SQL 单引号", "文本操作", EscapeSqlText));
        entries.Add(new SearchEntry("命令", "还原 SQL 单引号", "文本操作", UnescapeSqlText));
        entries.Add(new SearchEntry("命令", "清理选中行缩进", "文本操作", TrimLeadingWhitespace));
        entries.Add(new SearchEntry("命令", "压缩连续空行", "文本操作", CollapseBlankLines));
        entries.Add(new SearchEntry("命令", "切换 LF / CRLF", "文本操作", ToggleLineEndings));
        entries.Add(new SearchEntry("命令", "Tab 转空格", "文本操作", TabsToSpaces));
        entries.Add(new SearchEntry("命令", "空格转 Tab", "文本操作", SpacesToTabs));
        entries.Add(new SearchEntry("命令", "按字母排序选中行", "文本操作", () => SortSelectedLines()));
        entries.Add(new SearchEntry("命令", "反转选中行", "文本操作", ReverseSelectedLines));
        entries.Add(new SearchEntry("命令", "删除空白行", "文本操作", DeleteBlankLines));
        entries.Add(new SearchEntry("命令", "增加缩进", "Ctrl+]", () => IndentSelection(outdent: false)));
        entries.Add(new SearchEntry("命令", "减少缩进", "Ctrl+[", () => IndentSelection(outdent: true)));
        entries.Add(new SearchEntry("命令", "选中当前行", "Alt+L", SelectCurrentLine));
        entries.Add(new SearchEntry("命令", "向上复制当前行", "文本操作", DuplicateLineAbove));
        entries.Add(new SearchEntry("命令", "跳到匹配括号", "Ctrl+Shift+M", GoToMatchingBracket));
        entries.Add(new SearchEntry("命令", "清理行尾空白", "文本操作", TrimTrailingWhitespace));
        entries.Add(new SearchEntry("命令", "打开 SQL 文件…", "文件 · Ctrl+O", () => _ = OpenFileAsync()));
        entries.Add(new SearchEntry("命令", "全部保存", "文件", () => _ = SaveAllAsync()));
        entries.Add(new SearchEntry("命令", "从磁盘重新载入", "文件", () => _ = ReloadFileFromDiskAsync()));
        entries.Add(new SearchEntry("命令", "复制文件路径", "文件", () => _ = CopyFilePathAsync()));
        entries.Add(new SearchEntry("命令", "在文件管理器中显示", "文件", RevealFileInExplorer));
        entries.Add(new SearchEntry("命令", "复制当前查询页", "文件", DuplicateCurrentDocument));
        entries.Add(new SearchEntry("命令", "从剪贴板新建查询页", "文件", () => _ = NewQueryFromClipboardAsync()));
        entries.Add(new SearchEntry("命令", "聚合视图", "统计当前列", () =>
        {
            ToggleAggregation();
        }));
        entries.Add(new SearchEntry("命令", "转到行", "Ctrl+G", () => _ = GoToRowAsync()));
        entries.Add(new SearchEntry("命令", "隐藏空列", "当前结果", () =>
        {
            var hidden = _grid.HideEmptyColumns();
            SetStatus(hidden > 0 ? "已隐藏 " + hidden + " 个空列" : "没有全空列可隐藏");
        }));
        entries.Add(new SearchEntry("命令", "显示全部列", "当前结果", _grid.ShowAllColumns));
        entries.Add(new SearchEntry("命令", "导出 CSV", "当前结果", () => _ = ExportAsync("csv")));
        entries.Add(new SearchEntry("命令", "导出 Excel", "当前结果", () => _ = ExportAsync("xlsx")));
        entries.Add(new SearchEntry("命令", "导出 JSON", "当前结果", () => _ = ExportAsync("json")));
        entries.Add(new SearchEntry("命令", "导出 INSERT", "当前结果", () => _ = ExportAsync("insert")));
        entries.Add(new SearchEntry("命令", "连接数据源", "连接", () => _ = ShowConnectAsync()));
        entries.Add(new SearchEntry("命令", "断开连接", "连接", () => _ = DisconnectAsync()));
        entries.Add(new SearchEntry("命令", "重新载入结构", "结构树", () => _ = ReloadTreeAsync()));
        entries.Add(new SearchEntry("命令", "全部展开", "结构树", () => _tree.SetExpanded(true)));
        entries.Add(new SearchEntry("命令", "全部折叠", "结构树", () => _tree.SetExpanded(false)));
        entries.Add(new SearchEntry("命令", "结构树分组…", "文件夹 / 排序 / 移动", OpenGroupingPanel));
        entries.Add(new SearchEntry("命令", "内省级别与模型…", "取数深度 / 生命周期", OpenIntrospectionPanel));
        entries.Add(new SearchEntry("命令", "强制加载模型", "按当前级别重抓", () => _ = ForceLoadModelAsync()));
        entries.Add(new SearchEntry("命令", "遗忘模型", "清空内存模型", ForgetModelAction));
        entries.Add(new SearchEntry("命令", "下一个问题项", "切换器 / 诊断", SwitcherNextProblemAction));
        entries.Add(new SearchEntry("命令", "上一个问题项", "切换器 / 诊断", SwitcherPreviousProblemAction));
        entries.Add(new SearchEntry("命令", "切换器回退清单", "切换器 / 页签 + 对象", SwitcherFallbackAction));
        entries.Add(new SearchEntry("命令", "切换器前进", "切换器 / 回退遍历", SwitcherForwardFallbackAction));
        entries.Add(new SearchEntry("命令", "切换器后退", "切换器 / 回退遍历", SwitcherBackwardFallbackAction));
        entries.Add(new SearchEntry("命令", "迭代下一项", "切换器 / 直接激活", SwitcherIterateItemsFallbackAction));
        entries.Add(new SearchEntry("命令", "切换器：仅未修改过滤", "切换器 / 复选框", SwitcherRecentEditedChangedToggleAction));
        entries.Add(new SearchEntry("命令", "对象详情", "右侧面板", () =>
        {
            _showObjectDetail.IsChecked = true;
            ToggleObjectPanel();
        }));
        entries.Add(new SearchEntry("命令", "执行历史", "右侧面板", () =>
        {
            _showHistory.IsChecked = true;
            ToggleHistoryPanel();
        }));
        entries.Add(new SearchEntry("命令", "会话与锁", "窗口", () => _ = SessionsWindow.ShowAsync(this, _session, _connectionName)));
        entries.Add(new SearchEntry("命令", "数据库目录", "函数、设置、排序规则、类型", () =>
        {
            if (_session is { } live)
            {
                CatalogWindow.ShowFor(live, this, InsertTextAtCaret);
            }
        }));
        entries.Add(new SearchEntry("命令", "退出", "关闭窗口", Close));

        _search.SetEntries(entries);
        _search.Open();
    }

    /// <summary>把被隐藏模式里的对象补进搜索候选，标注它们不在当前视图。</summary>
    private async Task LoadHiddenSchemasIntoSearchAsync()
    {
        if (_session is null)
        {
            return;
        }

        foreach (var schema in _hiddenSchemas)
        {
            IReadOnlyList<DbObject> objects;
            try
            {
                objects = await _session.GetObjectsAsync(schema, CancellationToken.None);
            }
            catch (ProviderException ex)
            {
                SetStatus("读取隐藏模式失败：" + ex.Message, error: true);
                continue;
            }

            foreach (var item in objects)
            {
                var target = item;
                _extraSearchEntries.Add(new SearchEntry(
                    "对象（隐藏）",
                    target.Name,
                    target.Schema + " · " + target.Kind + " · 不在当前视图",
                    () =>
                    {
                        if (target.Kind.Equals("table", StringComparison.OrdinalIgnoreCase)
                            || target.Kind.Equals("view", StringComparison.OrdinalIgnoreCase))
                        {
                            OpenTable(target.Schema, target.Name);
                        }
                        else
                        {
                            ShowDefinition(new ObjectRef(target.Schema, target.Name, target.Kind));
                        }
                    }));
            }
        }

        SetStatus("已补入隐藏模式的 " + _extraSearchEntries.Count + " 个对象");
        OpenSearch();
    }

    /// <summary>重新拉一遍结构树，连接和页签都不动。</summary>
    private async Task ReloadTreeAsync()
    {
        if (_session is null)
        {
            SetStatus("尚未连接");
            return;
        }

        await _tree.LoadAsync(_session, _connectionName, SavedConnections(), _hiddenSchemas, hidden => _ = ApplyHiddenSchemasAsync(hidden));
        SyncTreeConnectionStates();
        _diagramContainer = _tree.CurrentContainer;
        SetStatus("结构已重新载入");
    }

    /// <summary>按连接名取被隐藏的模式。</summary>
    private IReadOnlyList<string> HiddenSchemasFor(string connectionName) =>
        _settings.HiddenSchemas.TryGetValue(connectionName, out var hidden) ? hidden : Array.Empty<string>();

    /// <summary>隐藏/恢复模式：写回设置再重拉树，重启后仍然生效。</summary>
    private async Task ApplyHiddenSchemasAsync(IReadOnlyList<string> hidden)
    {
        _hiddenSchemas = hidden;
        PersistHiddenSchemas(_connectionName, hidden);
        if (_session is not null)
        {
            if (_tree.SavedNodeForTest(_connectionName) is { } node)
            {
                await _tree.LoadConnectionAsync(_session, node, hidden);
            }
            else
            {
                await _tree.LoadAsync(_session, _connectionName, SavedConnections(), _hiddenSchemas, value => _ = ApplyHiddenSchemasAsync(value));
            }

            SyncTreeConnectionStates();
        }

        SetStatus(hidden.Count == 0 ? "已显示全部模式" : "已隐藏 " + hidden.Count + " 个模式");
    }

    /// <summary>自检用：写入树内搜索词，打印命中数。</summary>
    internal void TreeFilterForTest(string text)
    {
        var hits = _tree.ApplyFilter(text);
        Console.WriteLine("TREE_FILTER=" + text + " hits=" + hits);
    }

    /// <summary>自检用：切一次明暗，截图核对两套配色在运行时的效果。</summary>
    internal void ToggleThemeForTest() => ToggleTheme();

    /// <summary>自检用：直接切到浅色，避免跟随系统判定影响截图口径。</summary>
    internal void ApplyLightThemeForTest() => ThemeManager.Apply(false);

    /// <summary>自检用：直接切到深色。</summary>
    internal void ApplyDarkThemeForTest() => ThemeManager.Apply(true);

    /// <summary>自检用：改完偏好后重放一次设置消费侧接线。</summary>
    internal void ApplySettingsForTest() => ApplySettings();

    /// <summary>自检用：给当前表数据页写入筛选词。</summary>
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

    /// <summary>Ctrl+Q：光标处的对象名能对上已载入的对象就出浮层，对不上不猜。</summary>
    private async Task ShowQuickDocAsync()
    {
        var session = _session;
        if (session is null)
        {
            SetStatus("尚未连接");
            return;
        }

        var word = CaretWord();
        if (word.Length == 0)
        {
            SetStatus("光标不在对象名上");
            return;
        }

        var name = word.Contains('.', StringComparison.Ordinal) ? word[(word.LastIndexOf('.') + 1)..] : word;
        var target = _tree.LoadedObjects()
            .FirstOrDefault(item => item.Name.Equals(name, StringComparison.OrdinalIgnoreCase)
                                    && (item.Kind == "table" || item.Kind == "view"));
        if (target is null)
        {
            var column = await ResolveColumnAsync(session, word);
            if (column is { } found)
            {
                SetStatus("列文档 " + found.Table.Name + "." + found.Column);
                await _quickDoc.ShowColumnAsync(session, found.Table.Container, found.Table.Name, found.Column);
                return;
            }

            SetStatus("没有名为 " + word + " 的表、视图或列");
            return;
        }

        SetStatus("对象文档 " + target.Name);
        await _quickDoc.ShowAsync(session, target.Container, target.Name, target.Kind);
    }

    /// <summary>无人值守复核用：写入 SQL 并把光标停在某个标识符上再按 Ctrl+Q。</summary>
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
    internal async Task ColumnDocForTestAsync(string schema, string table, string column)
    {
        _editor.Text = "select " + column + " from " + schema + "." + table + ";";
        _editor.TextArea.Caret.Offset = 8;
        _editor.Focus();
        await ShowQuickDocAsync();
        await Task.Delay(500);
        Console.WriteLine("COLQDOC=" + _quickDoc.IsVisible + " COLUMN=" + _quickDoc.ColumnName + " TITLE=" + _quickDoc.ObjectName);
    }

    /// <summary>无人值守复核用：复制查询页与从剪贴板新建。</summary>
    internal async Task<string> DebugWorkspaceAsync()
    {
        var before = _queryDocs.Count;
        DuplicateCurrentDocument();
        var afterDup = _queryDocs.Count;
        var duplicatedTitle = _activeQuery?.Title;
        var clipboardWrite = await ClipboardText.SetAsync(this, "select 42 as answer");
        await NewQueryFromClipboardAsync();
        var clipboardText = _editor.Text;
        return "TABS=" + before + "->" + afterDup + " DUP_TITLE=" + duplicatedTitle +
               " CLIP_WRITE=" + (clipboardWrite ? "PASS" : "FAIL") +
               " CLIP=" + clipboardText.ReplaceLineEndings("|");
    }

    /// <summary>无人值守复核用：表数据页的 25 种扩展复制格式。</summary>
    internal async Task<string> DebugExtendedFormatsAsync(string schema, string table)
    {
        var document = await OpenTableDocumentAsync(schema, table);
        return document is null ? "NO_DOC" : document.DebugExtendedFormats();
    }

    /// <summary>自检：固定页签、关闭未修改、关闭左侧与关闭全部。</summary>
    internal string DebugTabPolicies()
    {
        AddQueryTab();
        AddQueryTab();
        TogglePinnedDocument();
        var pinnedTitle = _activeQuery?.HeaderText?.Text ?? string.Empty;
        var before = _docOrder.Count;
        CloseUnmodifiedDocuments();
        var afterUnmodified = _docOrder.Count;
        CloseAllDocuments();
        var afterAll = _docOrder.Count;
        TogglePinnedDocument();
        CloseAllDocuments();
        var afterUnpin = _docOrder.Count;
        AddQueryTab();
        return "BEFORE=" + before + " PINNED=" + pinnedTitle + " UNMODIFIED=" + afterUnmodified +
               " ALL_KEEP_PIN=" + afterAll + " UNPIN_ALL=" + afterUnpin;
    }

    /// <summary>自检：导航历史、书签、语句/空行跳转、扩选与同词跳转。</summary>
    internal string DebugNavigation()
    {
        _editor.Text = "select alpha;\n\nselect beta;\nselect alpha;";
        _editor.TextArea.Caret.Offset = 0;
        _editor.TextArea.Caret.Line = 3;
        _editor.TextArea.Caret.Line = 4;
        NavigateBack();
        var back1 = _editor.TextArea.Caret.Line;
        NavigateBack();
        var back2 = _editor.TextArea.Caret.Line;
        NavigateForward();
        var forward = _editor.TextArea.Caret.Line;

        _editor.TextArea.Caret.Line = 2;
        _editor.TextArea.Caret.Column = 1;
        ToggleBookmark();
        var bookmarks = ActiveBookmarks().Count;
        GoToAdjacentBookmark(forward: true);
        var bookmarkLine = _editor.TextArea.Caret.Line;
        ClearBookmarks();
        var afterClear = ActiveBookmarks().Count;
        SetBookmarkSlot(1);
        var slotLine = ActiveSlots()[1];
        GoToBookmarkSlot(1);
        var slotJump = _editor.TextArea.Caret.Line;
        ClearBookmarkSlots();
        var slotAfter = ActiveSlots().Count;

        _editor.TextArea.Caret.Line = 1;
        _editor.TextArea.Caret.Column = 1;
        GoToAdjacentBlankLine(forward: true);
        var blank = _editor.TextArea.Caret.Line;
        _editor.TextArea.Caret.Offset = 0;
        GoToAdjacentStatement(forward: true);
        var statement = _editor.TextArea.Caret.Offset;

        _editor.TextArea.Caret.Offset = 7;
        SelectCurrentWord();
        var word = _editor.TextArea.Selection.GetText();
        _selectionPath.Clear();
        ExpandSelection();
        var expand1 = _editor.TextArea.Selection.SurroundingSegment.Length;
        ExpandSelection();
        var expand2 = _editor.TextArea.Selection.SurroundingSegment.Length;
        _editor.Select(0, 0);
        _editor.TextArea.Caret.Line = 3;
        _editor.TextArea.Caret.Column = 1;
        ToggleBookmark();
        _editor.Focus();
        return "BACK=" + back1 + "/" + back2 + " FWD=" + forward +
               " BOOK=" + bookmarks + "/" + bookmarkLine + "/" + afterClear +
               " SLOT=" + slotLine + "/" + slotJump + "/" + slotAfter +
               " BLANK=" + blank + " STMT=" + statement +
               " WORD=" + word + " EXPAND=" + expand1 + "<" + expand2;
    }

    /// <summary>自检：43 个 SQL 模板逐个插入，确认 $0 被移除且正文非空。</summary>
    internal string DebugKeywords()
    {
        var all = SqlKeywordCatalog.All;
        var duplicates = all.GroupBy(static keyword => keyword.Name).Count(group => group.Count() > 1);
        var categories = all.Select(static keyword => keyword.Category).Distinct().Count();
        var completion = new SqlCompletionProvider(_schema.Tables)
            .GetAsync(new CompletionRequest("select gr", 9, null, null), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var matched = completion.Count(item => item.Kind == "keyword");
        return "KEYWORDS=" + all.Count + " DUP=" + duplicates + " CATS=" + categories + " GR=" + matched;
    }

    /// <summary>自检：服务器目录四类条目数量与筛选结果。</summary>
    internal async Task<string> DebugCatalogAsync()
    {
        if (_session is null)
        {
            return "NO_SESSION";
        }

        var catalog = await DatabaseCatalog.LoadPostgresAsync(_session, CancellationToken.None);
        var st = DatabaseCatalog.Filter(catalog.Functions, "st_").Count;
        var timeout = DatabaseCatalog.Filter(catalog.Settings, "timeout").Count;
        var icu = DatabaseCatalog.Filter(catalog.Collations, "icu").Count;
        var enumTypes = DatabaseCatalog.Filter(catalog.Types, "enum").Count;
        return "FUNCS=" + catalog.Functions.Count +
               " SETTINGS=" + catalog.Settings.Count +
               " COLLATIONS=" + catalog.Collations.Count +
               " TYPES=" + catalog.Types.Count +
               " TOTAL=" + catalog.Total +
               " FILTER_ST=" + st +
               " FILTER_TIMEOUT=" + timeout +
               " FILTER_ICU=" + icu +
               " FILTER_ENUM=" + enumTypes;
    }

    internal string DebugFunctions()
    {
        var all = SqlFunctionCatalog.All.Concat(SqlFunctionCatalogMore.All).ToArray();
        var duplicates = all.GroupBy(static function => function.Name).Count(group => group.Count() > 1);
        var categories = all.Select(static function => function.Category).Distinct().Count();
        var postgis = all.Count(static function => function.Name.StartsWith("ST_", StringComparison.Ordinal));
        var completion = new SqlCompletionProvider(_schema.Tables)
            .GetAsync(new CompletionRequest("select st_", 10, null, null), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var matched = completion.Count(item => item.Kind == "function");
        return "FUNCS=" + all.Length + " NEW=" + SqlFunctionCatalogMore.All.Count + " DUP=" + duplicates +
               " CATS=" + categories + " ST=" + postgis + " MATCH=" + matched;
    }

    internal string DebugSqlTemplates()
    {
        var ok = 0;
        foreach (var template in SqlTemplates.All)
        {
            _editor.Text = string.Empty;
            InsertSqlTemplate(template);
            if (_editor.Text is { Length: > 0 } text && !text.Contains("$0", StringComparison.Ordinal))
            {
                ok++;
            }
        }

        _editor.Text = string.Empty;
        var duplicates = SqlTemplates.All.GroupBy(static template => template.Title).Count(group => group.Count() > 1);
        return "TEMPLATES=" + ok + "/" + SqlTemplates.All.Count + " DUP=" + duplicates;
    }

    /// <summary>自检：页签批量导航、移动、排序与字号。</summary>
    internal string DebugBulkTabs()
    {
        AddQueryTab();
        AddQueryTab();
        AddQueryTab();
        AddQueryTab();
        var total = _docOrder.Count;
        var numbers = 0;
        for (var number = 1; number <= 9; number++)
        {
            GoToDocumentNumber(number);
            if (number > total || _docTabs.SelectedIndex == number - 1)
            {
                numbers++;
            }
        }

        GoToFirstDocument();
        var first = _docTabs.SelectedIndex;
        GoToLastDocument();
        var last = _docTabs.SelectedIndex;
        GoToDocumentNumber(2);
        var second = _docTabs.SelectedIndex;
        MoveCurrentDocument(1);
        var moved = _docTabs.SelectedIndex;
        SortDocumentsByTitle();
        var sorted = string.Join("|", _docOrder.Select(DocumentTitle));
        CloseDuplicateDocuments();
        var deduped = _docOrder.Count;
        var beforeZoom = _settings.EditorFontSize;
        ZoomEditor(1);
        ZoomEditor(-1);
        ResetEditorZoom();
        return "NUMBERS=" + numbers + "/9 TOTAL=" + total + " FIRST=" + first + " LAST=" + last + " SECOND=" + second +
               " MOVED=" + moved + " SORTED=" + sorted + " DEDUP=" + deduped +
               " ZOOM=" + beforeZoom + "/" + _settings.EditorFontSize;
    }

    /// <summary>自检用：展开第一个表节点的右键菜单，可顺带触发"生成 SELECT"。</summary>
    internal async Task OpenTreeMenuForTestAsync()
    {
        if (_tree.FindFirstObjectNode() is null)
        {
            _tree.SetExpanded(true);
            await Task.Delay(1200);
        }

        var node = _tree.FindFirstObjectNode();
        if (node?.ContextMenu is not { } menu)
        {
            Console.WriteLine("TREE_MENU node=none");
            return;
        }

        var headers = string.Join("|", menu.Items.OfType<MenuItem>().Select(item => item.Header));
        Console.WriteLine($"TREE_MENU items={menu.Items.Count} headers={headers}");

        if (Environment.GetEnvironmentVariable("DS_UI_TREE_SELECT") == "1")
        {
            if (node.Tag is ObjectRef reference)
            {
                GenerateSelect(reference);
            }

            return;
        }

        menu.Open(node);
    }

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
        var selected = _tree.View.SelectedItem as TreeViewItem;
        if (selected?.Tag is SchemaRef schema)
        {
            await SwitchSchemaAsync(schema.Name);
            return;
        }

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

    /// <summary>自检用：整棵树展开，等下层的异步加载完成再截图。</summary>
    internal void ExpandTreeForTest() => _tree.SetExpanded(true);

    /// <summary>自检用：把隐藏模式补进搜索并查一个词。</summary>
    internal async Task SearchHiddenForTestAsync(string query)
    {
        await LoadHiddenSchemasIntoSearchAsync();
        var count = _search.SetQueryForTest(query ?? string.Empty);
        Console.WriteLine("SEARCH_ALL extra=" + _extraSearchEntries.Count + " count=" + count);
    }

    /// <summary>自检用：隐藏一个模式并回写设置。</summary>
    internal Task HideSchemaForTestAsync(string schema) =>
        ApplyHiddenSchemasAsync(_hiddenSchemas.Append(schema).Distinct(StringComparer.OrdinalIgnoreCase).ToArray());

    internal Task ShowAllSchemasForTestAsync() => ApplyHiddenSchemasAsync(Array.Empty<string>());

    internal string HiddenSchemasForTest() => string.Join(",", _hiddenSchemas);

    /// <summary>自检用：单独渲染设置窗。</summary>
    internal Window CreateSettingsForTest() => new SettingsWindow(_settings, ApplySettings);
}
