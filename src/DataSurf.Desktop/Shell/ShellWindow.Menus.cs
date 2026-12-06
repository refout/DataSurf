using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using DataSurf.Abstractions;

namespace DataSurf.Desktop.Shell;
/// <summary>
/// 主菜单与各子菜单装配、菜单项与编号辅助。
/// </summary>
internal sealed partial class ShellWindow
{
    /// <summary>自检用：展开全局菜单。</summary>
    internal void OpenMenuForTest()
    {
        _menuButton?.Flyout?.ShowAt(_menuButton);
        var headers = (_menuButton?.Flyout as MenuFlyout)?.Items
            .OfType<MenuItem>()
            .Select(static item => item.Header?.ToString() ?? "-");
        Console.WriteLine("MENU open=" + (_menuButton?.Flyout?.IsOpen)
            + " items=" + (_menuButton?.Flyout as MenuFlyout)?.Items.Count
            + " headers=" + string.Join("|", headers ?? Array.Empty<string>()));
    }

    /// <summary>
    /// DataGrip 的新版主菜单：入口是左上角的导航图标，展开后按“文件 / 编辑 / 视图 /
    /// 运行 / 数据源 / 工具 / 帮助”分组，而不是把二十多条命令平铺成一张长单。
    /// </summary>
    private Control BuildMenu()
    {
        MenuItem Group(string header, params object[] children)
        {
            var group = new MenuItem { Header = header };
            foreach (var child in children)
            {
                group.Items.Add(child);
            }

            return group;
        }

        var export = Group(
            "导出结果",
            Item("CSV…", () => ExportAsync("csv")),
            Item("Excel 工作簿…", () => ExportAsync("xlsx")),
            Item("JSON…", () => ExportAsync("json")),
            Item("INSERT 语句…", () => ExportAsync("insert")));

        var file = Group(
            "文件",
            Item("新建查询页", () =>
            {
                AddQueryTab();
                return Task.CompletedTask;
            }),
            Item("打开控制台", () => { OpenConsole(); return Task.CompletedTask; }),
            Item("新建空控制台", () => { OpenConsoleNew(); return Task.CompletedTask; }),
            Item("生成查询的新控制台", () => { OpenConsoleNewGenerate(); return Task.CompletedTask; }),
            Item("从路径打开控制台…", OpenConsoleInPathPickerAsync),
            Item("打开任意数据源控制台…", OpenConsoleAnyAsync),
            Item("打开 SQL 文件…\tCtrl+O", OpenFileAsync),
            Item("保存\tCtrl+S", () => SaveFileAsync(saveAs: false)),
            Item("另存为…", () => SaveFileAsync(saveAs: true)),
            Item("全部保存", SaveAllAsync),
            Item("从磁盘重新载入", ReloadFileFromDiskAsync),
            new Separator(),
            Item("复制文件路径", () => { _ = CopyFilePathAsync(); return Task.CompletedTask; }),
            Item("在文件管理器中显示", () => { RevealFileInExplorer(); return Task.CompletedTask; }),
            Item("复制当前查询页", () => { DuplicateCurrentDocument(); return Task.CompletedTask; }),
            Item("从剪贴板新建查询页", () => { _ = NewQueryFromClipboardAsync(); return Task.CompletedTask; }),
            new Separator(),
            Item("本地历史…\tCtrl+Shift+H", ShowFileHistoryAsync),
            Item("编辑器本地历史…", () => { ShowLocalHistory(); return Task.CompletedTask; }),
            export,
            new Separator(),
            Item("恢复关闭的查询页\tCtrl+Shift+T", () => { ReopenClosedDocument(); return Task.CompletedTask; }),
            Item("下一个页签\tCtrl+Tab", () => { CycleDocument(1); return Task.CompletedTask; }),
            Item("上一个页签\tCtrl+Shift+Tab", () => { CycleDocument(-1); return Task.CompletedTask; }),
            Item("重命名当前页签…", () => RenameActiveTabAsync()),
            Item("关闭右侧页签", () => { CloseDocumentsToRight(); return Task.CompletedTask; }),
            Item("关闭左侧页签", () => { CloseDocumentsToLeft(); return Task.CompletedTask; }),
            Item("关闭未修改页签", () => { CloseUnmodifiedDocuments(); return Task.CompletedTask; }),
            Item("关闭重复页签", () => { CloseDuplicateDocuments(); return Task.CompletedTask; }),
            Item("按标题排序页签", () => { SortDocumentsByTitle(); return Task.CompletedTask; }),
            Item("页签左移", () => { MoveCurrentDocument(-1); return Task.CompletedTask; }),
            Item("页签右移", () => { MoveCurrentDocument(1); return Task.CompletedTask; }),
            Item("第一个页签", () => { GoToFirstDocument(); return Task.CompletedTask; }),
            Item("最后一个页签", () => { GoToLastDocument(); return Task.CompletedTask; }),
            Item("下一个修改页", () => { CycleModifiedDocument(1); return Task.CompletedTask; }),
            Item("上一个修改页", () => { CycleModifiedDocument(-1); return Task.CompletedTask; }),
            new MenuItem
            {
                Header = "转到页签",
                Items =
                {
                    TabNumberItem(1), TabNumberItem(2), TabNumberItem(3), TabNumberItem(4), TabNumberItem(5),
                    TabNumberItem(6), TabNumberItem(7), TabNumberItem(8), TabNumberItem(9),
                },
            },
            Item("固定 / 取消固定页签", () => { TogglePinnedDocument(); return Task.CompletedTask; }),
            Item("固定全部页签", () => { PinAllDocuments(true); return Task.CompletedTask; }),
            Item("取消固定全部页签", () => { PinAllDocuments(false); return Task.CompletedTask; }),
            Item("重命名页签…", () => { _ = RenameCurrentDocumentAsync(); return Task.CompletedTask; }),
            Item("页签移到最前", () => { MoveCurrentDocumentToEdge(last: false); return Task.CompletedTask; }),
            Item("页签移到最后", () => { MoveCurrentDocumentToEdge(last: true); return Task.CompletedTask; }),
            Item("复制页签标题", () => { _ = CopyTabTitleAsync(); return Task.CompletedTask; }),
            Item("关闭其他页", () => { CloseOtherDocuments(); return Task.CompletedTask; }),
            Item("关闭全部页", () => { CloseAllDocuments(); return Task.CompletedTask; }),
            Item("关闭当前页", () =>
            {
                if (_docOrder.Count > 0)
                {
                    CloseDocument(Math.Clamp(_docTabs.SelectedIndex, 0, _docOrder.Count - 1));
                }

                return Task.CompletedTask;
            }),
            Item("退出", () =>
            {
                Close();
                return Task.CompletedTask;
            }));

        var navigate = Group(
            "导航",
            Item("后退\tAlt+Left", () => { NavigateBack(); return Task.CompletedTask; }),
            Item("前进\tAlt+Right", () => { NavigateForward(); return Task.CompletedTask; }),
            Item("导航历史…", () => { ShowNavigationHistory(); return Task.CompletedTask; }),
            Item("清除导航历史", () => { ClearNavigationHistory(); return Task.CompletedTask; }),
            Item("上次编辑位置", () => { GoToLastEdit(); return Task.CompletedTask; }),
            new Separator(),
            Item("切换书签\tF11", () => { ToggleBookmark(); return Task.CompletedTask; }),
            Item("下一个书签\tCtrl+F11", () => { GoToAdjacentBookmark(forward: true); return Task.CompletedTask; }),
            Item("上一个书签\tCtrl+Shift+F11", () => { GoToAdjacentBookmark(forward: false); return Task.CompletedTask; }),
            Item("书签列表…", () => { ShowBookmarks(); return Task.CompletedTask; }),
            Item("清除当前页书签", () => { ClearBookmarks(); return Task.CompletedTask; }),
            BuildBookmarkSlotMenu(),
            Item("助记符书签…", () => { ShowMnemonicBookmark(); return Task.CompletedTask; }),
            Item("书签槽位列表…", () => { ShowBookmarksListView(); return Task.CompletedTask; }),
            Item("新建书签", () => { CreateBookmarkOnCaret(); return Task.CompletedTask; }),
            Item("分配下一个书签槽", () => { AddAnotherBookmarkSlot(); return Task.CompletedTask; }),
            Item("收藏全部打开页签", () => { BookmarkOpenTabs(); return Task.CompletedTask; }),
            BuildBookmarkOptionsMenu(),
            new Separator(),
            Item("切换器…", () => { OpenSwitcher(); return Task.CompletedTask; }),
            Item("切换器下一个", () => { SwitcherForward(); return Task.CompletedTask; }),
            Item("切换器上一个", () => { SwitcherBackward(); return Task.CompletedTask; }),
            Item("循环选择下一项", () => { SwitcherIterate(); return Task.CompletedTask; }),
            CheckItem("仅显示修改页", () => _switcher.ChangedOnly, () => ToggleSwitcherChangedOnly()),
            Item("下一候选分组", () => { SearchMoveToGroup(true); return Task.CompletedTask; }),
            Item("上一候选分组", () => { SearchMoveToGroup(false); return Task.CompletedTask; }),
            Item("候选下一标签页", () => { SearchCycleTab(true); return Task.CompletedTask; }),
            Item("候选上一标签页", () => { SearchCycleTab(false); return Task.CompletedTask; }),
            Item("全局搜索工具条", () => { OpenSearchEverywhereToolbar(); return Task.CompletedTask; }),
            Item("文件内查找用法", () => { ShowOccurrencesInFile(); return Task.CompletedTask; }),
            Item("高亮文件内用法", () => { HighlightUsageInFile(); return Task.CompletedTask; }),
            new Separator(),
            Item("下一处错误", () => { GotoNextErrorAction(); return Task.CompletedTask; }),
            Item("上一处错误", () => { GotoPreviousErrorAction(); return Task.CompletedTask; }),
            new Separator(),
            Item("下一条语句", () => { GoToAdjacentStatement(forward: true); return Task.CompletedTask; }),
            Item("上一条语句", () => { GoToAdjacentStatement(forward: false); return Task.CompletedTask; }),
            Item("下一个空行", () => { GoToAdjacentBlankLine(forward: true); return Task.CompletedTask; }),
            Item("上一个空行", () => { GoToAdjacentBlankLine(forward: false); return Task.CompletedTask; }),
            Item("文档第一行", () => { GoToDocumentEdge(last: false); return Task.CompletedTask; }),
            Item("文档最后一行", () => { GoToDocumentEdge(last: true); return Task.CompletedTask; }),
            new Separator(),
            Item("选中当前单词", () => { SelectCurrentWord(); return Task.CompletedTask; }),
            Item("扩大选区", () => { ExpandSelection(); return Task.CompletedTask; }),
            Item("缩小选区", () => { ShrinkSelection(); return Task.CompletedTask; }),
            Item("下一个相同单词", () => { GoToAdjacentOccurrence(forward: true); return Task.CompletedTask; }),
            Item("上一个相同单词", () => { GoToAdjacentOccurrence(forward: false); return Task.CompletedTask; }));

        var edit = Group(
            "编辑",
            Item("撤销\tCtrl+Z", () =>
            {
                _editor.Undo();
                return Task.CompletedTask;
            }),
            Item("重做\tCtrl+Y", () =>
            {
                _editor.Redo();
                return Task.CompletedTask;
            }),
            new Separator(),
            Item("剪切\tCtrl+X", () =>
            {
                _editor.Cut();
                return Task.CompletedTask;
            }),
            Item("复制\tCtrl+C", () =>
            {
                _editor.Copy();
                return Task.CompletedTask;
            }),
            Item("粘贴\tCtrl+V", () =>
            {
                _editor.Paste();
                return Task.CompletedTask;
            }),
            Item("全选\tCtrl+A", () =>
            {
                _editor.SelectAll();
                return Task.CompletedTask;
            }),
            new Separator(),
            Item("查找…\tCtrl+F", () =>
            {
                ShowFind(replace: false);
                return Task.CompletedTask;
            }),
            Item("替换…\tCtrl+H", () =>
            {
                ShowFind(replace: true);
                return Task.CompletedTask;
            }),
            Item("查找下一个\tF3", () =>
            {
                FindNext(forward: true);
                return Task.CompletedTask;
            }),
            Item("查找上一个\tShift+F3", () =>
            {
                FindNext(forward: false);
                return Task.CompletedTask;
            }),
            new Separator(),
            Item("格式化 SQL\tCtrl+Alt+L", () =>
            {
                FormatSql();
                return Task.CompletedTask;
            }),
            BuildSqlTemplateMenu(),
            BuildTextTransformMenu(),
            new MenuItem
            {
                Header = "行操作",
                Items =
                {
                    Item("复制选中或当前行\tCtrl+D", () => { DuplicateSelectionOrLine(); return Task.CompletedTask; }),
                    Item("删除当前行\tCtrl+Shift+K", () => { DeleteCurrentLine(); return Task.CompletedTask; }),
                    Item("上移当前行\tAlt+Up", () => { MoveCurrentLine(up: true); return Task.CompletedTask; }),
                    Item("下移当前行\tAlt+Down", () => { MoveCurrentLine(up: false); return Task.CompletedTask; }),
                    Item("在下方插入新行\tShift+Enter", () => { InsertLineBelow(); return Task.CompletedTask; }),
                    Item("在上方插入新行\tCtrl+Alt+Enter", () => { InsertLineAbove(); return Task.CompletedTask; }),
                    Item("删除到行尾\tCtrl+Shift+Delete", () => { DeleteToLineEnd(); return Task.CompletedTask; }),
                    new Separator(),
                    Item("切换行注释\tCtrl+/", () => { ToggleLineComment(); return Task.CompletedTask; }),
                    Item("插入当前时间", () => { InsertTimestamp(); return Task.CompletedTask; }),
                    new Separator(),
                    Item("转到行…\tCtrl+L", () => { _ = GoToEditorLineAsync(); return Task.CompletedTask; }),
                },
            },
            new MenuItem
            {
                Header = "语句",
                Items =
                {
                    Item("选中当前语句", () => { SelectCurrentStatement(); return Task.CompletedTask; }),
                    Item("复制当前语句", () => { _ = CopyCurrentStatementAsync(); return Task.CompletedTask; }),
                    Item("格式化当前语句\tCtrl+Alt+Shift+L", () => { FormatSelectionOrStatement(); return Task.CompletedTask; }),
                },
            },
            new MenuItem
            {
                Header = "文本操作",
                Items =
                {
                    Item("复制当前行\tCtrl+C（无选中）", () => { _ = CopyCurrentLineAsync(); return Task.CompletedTask; }),
                    Item("切换块注释\tCtrl+Shift+/", () => { ToggleBlockComment(); return Task.CompletedTask; }),
                    Item("切换大小写\tCtrl+Shift+U", () => { ToggleCase(); return Task.CompletedTask; }),
                    Item("合并行\tCtrl+Shift+J", () => { JoinLines(); return Task.CompletedTask; }),
                    Item("在光标处断行", () => { ConsoleSplitLine(); return Task.CompletedTask; }),
                    Item("选中内容转 JSON", () => { ShowSelectionAsJson(); return Task.CompletedTask; }),
                    Item("折叠同类行", () => { FoldLinesLikeThis(); return Task.CompletedTask; }),
                    Item("按字母排序选中行", () => { SortSelectedLines(); return Task.CompletedTask; }),
                    Item("按字母降序排序选中行", () => { SortSelectedLines(descending: true); return Task.CompletedTask; }),
                    Item("删除选中重复行", () => { RemoveDuplicateLines(); return Task.CompletedTask; }),
                    Item("删除连续重复行", () => { RemoveConsecutiveDuplicateLines(); return Task.CompletedTask; }),
                    Item("选中行末尾加逗号", () => { AppendToSelectedLines(","); return Task.CompletedTask; }),
                    Item("选中行末尾加分号", () => { AppendToSelectedLines(";"); return Task.CompletedTask; }),
                    Item("选中行转 SQL 字符串", () => { QuoteSelectedLines(); return Task.CompletedTask; }),
                    Item("转 snake_case", () => { ToSnakeCase(); return Task.CompletedTask; }),
                    Item("转 UPPER_SNAKE", () => { ToUpperSnakeCase(); return Task.CompletedTask; }),
                    Item("转 camelCase", () => { ToCamelCase(); return Task.CompletedTask; }),
                    Item("转义 SQL 单引号", () => { EscapeSqlText(); return Task.CompletedTask; }),
                    Item("还原 SQL 单引号", () => { UnescapeSqlText(); return Task.CompletedTask; }),
                    Item("清理选中行缩进", () => { TrimLeadingWhitespace(); return Task.CompletedTask; }),
                    Item("压缩连续空行", () => { CollapseBlankLines(); return Task.CompletedTask; }),
                    Item("切换 LF / CRLF", () => { ToggleLineEndings(); return Task.CompletedTask; }),
                    Item("Tab 转 4 空格", () => { TabsToSpaces(); return Task.CompletedTask; }),
                    Item("4 空格转 Tab", () => { SpacesToTabs(); return Task.CompletedTask; }),
                    Item("反转选中行", () => { ReverseSelectedLines(); return Task.CompletedTask; }),
                    Item("删除空白行", () => { DeleteBlankLines(); return Task.CompletedTask; }),
                    Item("清理行尾空白", () => { TrimTrailingWhitespace(); return Task.CompletedTask; }),
                    new Separator(),
                    Item("增加缩进\tCtrl+]", () => { IndentSelection(outdent: false); return Task.CompletedTask; }),
                    Item("减少缩进\tCtrl+[", () => { IndentSelection(outdent: true); return Task.CompletedTask; }),
                    Item("选中当前行\tAlt+L", () => { SelectCurrentLine(); return Task.CompletedTask; }),
                    Item("向上复制当前行", () => { DuplicateLineAbove(); return Task.CompletedTask; }),
                    Item("跳到匹配括号\tCtrl+Shift+M", () => { GoToMatchingBracket(); return Task.CompletedTask; }),
                },
            },
            Item("搜索…\tCtrl+K", () =>
            {
                OpenSearch();
                return Task.CompletedTask;
            }),
            Item("对象检索…\tCtrl+Alt+O", () => ObjectSearchWindow.ShowAsync(this, _session)),
            Item("跨对象全文检索…", () => { OpenFullTextSearch(); return Task.CompletedTask; }),
            Item("从编辑器定位结构树", () => { _ = ScrollFromEditorAsync(); return Task.CompletedTask; }),
            new Separator(),
            Item("设为比较基准", () =>
            {
                CaptureBaseline();
                return Task.CompletedTask;
            }),
            Item("与比较基准比较…", () =>
            {
                CompareWithBaseline();
                return Task.CompletedTask;
            }),
            Item("清除比较基准", () =>
            {
                _baselineResult = null;
                _baselineLabel = string.Empty;
                SetStatus("已清除比较基准");
                return Task.CompletedTask;
            }));

        _showObjectDetail.Header = "对象详情";
        _showObjectDetail.ToggleType = MenuItemToggleType.CheckBox;
        _showObjectDetail.IsChecked = false;
        _showObjectDetail.Click += (_, _) => ToggleObjectPanel();

        _showOutline.Header = "文件大纲";
        _showOutline.ToggleType = MenuItemToggleType.CheckBox;
        _showOutline.IsChecked = false;
        _showOutline.Click += (_, _) => ToggleOutlinePanel();

        _showHistory.Header = "执行历史";
        _showHistory.ToggleType = MenuItemToggleType.CheckBox;
        _showHistory.IsChecked = false;
        _showHistory.Click += (_, _) => ToggleHistoryPanel();

        _showAudit.Header = "审计";
        _showAudit.ToggleType = MenuItemToggleType.CheckBox;
        _showAudit.IsChecked = false;
        _showAudit.Click += (_, _) =>
        {
            if (_showAudit.IsChecked == true)
            {
                _auditPanel.ShowPanel();
            }
            else
            {
                _auditPanel.HidePanel();
            }
        };

        _themeItem.Header = "浅色模式";
        _themeItem.ToggleType = MenuItemToggleType.CheckBox;
        _themeItem.IsChecked = _settings.ThemeMode.Equals("light", StringComparison.OrdinalIgnoreCase);
        _themeItem.Click += (_, _) => ToggleTheme();

        var view = Group(
            "视图",
            _showObjectDetail,
            _showOutline,
            _showHistory,
            _showAudit,
            BuildToolWindowMenu(),
            new Separator(),
            Item("显示结果", () =>
            {
                ShowResultTab(ResultTab.Data);
                return Task.CompletedTask;
            }),
            Item("显示输出", () =>
            {
                ShowResultTab(ResultTab.Output);
                return Task.CompletedTask;
            }),
            Item("显示执行计划", () =>
            {
                ShowResultTab(ResultTab.Plan);
                return Task.CompletedTask;
            }),
            Item("DBMS 输出面板", () => { ShowDbmsOutput(); return Task.CompletedTask; }),
            Item("清空输出", () => { ClearConsoleOutput(); return Task.CompletedTask; }),
            ShortenTabTitlesMenuItem(),
            Item("最小化 / 展开结果区", () =>
            {
                ToggleResultCollapsed();
                return Task.CompletedTask;
            }),
            new Separator(),
            _themeItem,
            Item("显示 / 隐藏行号", () => { ToggleLineNumbers(); return Task.CompletedTask; }),
            Item("高亮 / 取消当前行", () => { ToggleCurrentLineHighlight(); return Task.CompletedTask; }),
            Item("放大编辑器\tCtrl+=", () => { ZoomEditor(1); return Task.CompletedTask; }),
            Item("缩小编辑器\tCtrl+-", () => { ZoomEditor(-1); return Task.CompletedTask; }),
            Item("重置编辑器字号\tCtrl+0", () => { ResetEditorZoom(); return Task.CompletedTask; }),
            new Separator(),
            Item("当前列值分布…", () => { ShowFrequencyWindow(); return Task.CompletedTask; }),
            Item("复制值分布", () => { _ = CopyFrequencyAsync(); return Task.CompletedTask; }),
            Item("转置结果…", () => { ShowTransposeWindow(); return Task.CompletedTask; }),
            Item("复制转置 TSV", () => { _ = CopyTransposeAsync(); return Task.CompletedTask; }),
            Item("跳到下一个 NULL", () => { ActiveGrid.GoToAdjacentNull(forward: true, nonNull: false); return Task.CompletedTask; }),
            Item("跳到上一个 NULL", () => { ActiveGrid.GoToAdjacentNull(forward: false, nonNull: false); return Task.CompletedTask; }),
            Item("跳到下一个非 NULL", () => { ActiveGrid.GoToAdjacentNull(forward: true, nonNull: true); return Task.CompletedTask; }),
            Item("跳到上一个非 NULL", () => { ActiveGrid.GoToAdjacentNull(forward: false, nonNull: true); return Task.CompletedTask; }),
            Item("当前列第一个值", () => { ActiveGrid.GoToColumnEdge(last: false); return Task.CompletedTask; }),
            Item("当前列最后一个值", () => { ActiveGrid.GoToColumnEdge(last: true); return Task.CompletedTask; }),
            Item("复制当前列唯一值", () => { _ = CopyGridTextAsync(ActiveGrid.UniqueValuesText(), "已复制唯一值"); return Task.CompletedTask; }),
            Item("复制当前列非空值", () => { _ = CopyGridTextAsync(ActiveGrid.NonNullValuesText(), "已复制非空值"); return Task.CompletedTask; }),
            Item("复制当前列 NULL 行号", () => { _ = CopyGridTextAsync(ActiveGrid.NullRowNumbersText(), "已复制 NULL 行号"); return Task.CompletedTask; }),
            new Separator(),
            Item("在结果中查找…", () => { _ = FindInGridAsync(); return Task.CompletedTask; }),
            Item("查找下一个", () => { FindNextInGrid(); return Task.CompletedTask; }),
            Item("记录视图…", () => { GridRecordWindow.ShowFor(ActiveGrid, this); return Task.CompletedTask; }),
            Item("图表视图…", () => { GridChartWindow.ShowFor(ActiveGrid, this); return Task.CompletedTask; }),
            Item("转置视图…", () => { GridTransposeWindow.ShowFor(ActiveGrid, this); return Task.CompletedTask; }),
            Item("重置视图", () => { ActiveGrid.ResetView(); return Task.CompletedTask; }),
            Item("列…", () => { GridColumnsWindow.ShowFor(ActiveGrid, this); return Task.CompletedTask; }),
            Item("最大化当前单元格…", () => { ShowCurrentCell(); return Task.CompletedTask; }),
            Item("关闭单元格查看器", () => { CloseCellTextViewer(); return Task.CompletedTask; }),
            Item("在编辑器中打开单元格…", () =>
            {
                if (ActiveGrid.TryGetCurrentCell(out var column, out var value))
                {
                    ShowTextInEditor(column, System.Convert.ToString(value) ?? "NULL");
                }

                return Task.CompletedTask;
            }),
            Item("比较当前单元格…", () =>
            {
                if (ActiveGrid.TryGetCurrentCellText(out var column, out var text))
                {
                    _ = CompareCurrentCellAsync(column, text);
                }

                return Task.CompletedTask;
            }),
            Item("重命名当前列…", () =>
            {
                var index = ActiveGrid.CurrentOutputColumn;
                if (index >= 0)
                {
                    _ = RenameGridColumnAsync(index, ActiveGrid.DisplayColumnNameAt(index));
                }

                return Task.CompletedTask;
            }),
            Item("单元格另存为…", () => { _ = SaveCurrentCellAsync(); return Task.CompletedTask; }),
            Item("固定当前列", () => { SetStatus(ActiveGrid.PinCurrentColumn() ? "已固定当前列" : "没有可固定的列"); return Task.CompletedTask; }),
            Item("取消全部固定", () => { ActiveGrid.UnpinAllColumns(); SetStatus("已取消列固定"); return Task.CompletedTask; }),
            new MenuItem
            {
                Header = "分页",
                Items =
                {
                    Item("第一页", () => { ActiveGrid.GoToPage(1); SetStatus(ActiveGrid.PageStatus()); return Task.CompletedTask; }),
                    Item("上一页", () => { ActiveGrid.GoToPage(ActiveGrid.CurrentPage - 1); SetStatus(ActiveGrid.PageStatus()); return Task.CompletedTask; }),
                    Item("下一页", () => { ActiveGrid.GoToPage(ActiveGrid.CurrentPage + 1); SetStatus(ActiveGrid.PageStatus()); return Task.CompletedTask; }),
                    Item("最后一页", () => { ActiveGrid.GoToPage(ActiveGrid.PageCount); SetStatus(ActiveGrid.PageStatus()); return Task.CompletedTask; }),
                    Item("分页状态", () => { SetStatus(ActiveGrid.PageStatus()); return Task.CompletedTask; }),
                },
            },
            Item("预览 DML…", () => { ShowEditDmlPreview(); return Task.CompletedTask; }),
            Item("重新执行结果查询", ReloadCurrentResultAsync),
            Item("恢复列原始顺序", () => { ActiveGrid.RestoreOriginalOrder(); return Task.CompletedTask; }),
            Item("取消当前列固定", () => { ActiveGrid.UnpinSelectedColumn(); return Task.CompletedTask; }),
            Item("清空当前单元格改动", () => { ActiveGrid.ClearCurrentCellEdit(); return Task.CompletedTask; }),
            Item("按列条件筛选…", () => PromptColumnConditionAsync(ActiveGrid.CurrentOutputColumn)),
            Item("显示 / 隐藏筛选行", () => { ActiveGrid.FilterRowVisible = !ActiveGrid.FilterRowVisible; return Task.CompletedTask; }),
            Item("置 NULL（预览 UPDATE）", () => { PreviewSetCurrentCellAsync(null); return Task.CompletedTask; }),
            Item("置默认值（预览 UPDATE）", () => { PreviewSetCurrentCellAsync(DefaultCellValue.Instance); return Task.CompletedTask; }),
            Item("提交修改并结束事务", SubmitAndCommitAsync),
            Item("在编辑器打开并执行结果查询", OpenAndExecuteResultSetQueryAsync),
            Item("高亮编辑器中的结果查询", () => { HighlightResultSetQuery(); return Task.CompletedTask; }),
            Item("复制列名与类型", () => { _ = CopyGridTextAsync(ActiveGrid.ColumnNamesAndTypesText(), "已复制列名与类型"); return Task.CompletedTask; }),
            Item("复制结果查询", () => { _ = CopyGridTextAsync(_lastSql, "已复制结果查询"); return Task.CompletedTask; }),
            Item("显示结果查询…", () =>
            {
                new InfoWindow("结果查询", "生成当前结果的 SQL", string.IsNullOrWhiteSpace(_lastSql) ? "当前没有执行记录" : _lastSql).ShowDialog(this);
                return Task.CompletedTask;
            }),
            Item("复制分页 SQL", () =>
            {
                _ = CopyGridTextAsync(_pagingLastPageSql ?? string.Empty, string.IsNullOrWhiteSpace(_pagingLastPageSql) ? "当前没有分页 SQL" : "已复制分页 SQL");
                return Task.CompletedTask;
            }),
            Item("显示分页 SQL…", () =>
            {
                new InfoWindow("分页 SQL", "本页实际执行的 SQL", string.IsNullOrWhiteSpace(_pagingLastPageSql) ? "当前没有分页 SQL" : _pagingLastPageSql).ShowDialog(this);
                return Task.CompletedTask;
            }),
            BuildGridBulkMenu(),
            BuildGridMoreMenu(),
            Item("全部展开", () =>
            {
                _tree.SetExpanded(true);
                return Task.CompletedTask;
            }),
            Item("全部折叠", () =>
            {
                _tree.SetExpanded(false);
                return Task.CompletedTask;
            }));

        var run = Group(
            "运行",
            Item("执行光标处语句\tF5", ExecuteAsync),
            Item("执行选中/多行语句", ExecuteMultilineAsync),
            Item("执行光标语句（直跑）", ExecuteCaretPlainAsync),
            Item("执行选中语句", ExecuteSelectionAsync),
            Item("执行片段", ExecuteSnippetAsync),
            Item("执行整个脚本", ExecuteScriptAsync),
            Item("执行计划…", ExplainAsync),
            Item("执行计划（Analyze + Buffers）…", ExplainAnalyzeAsync),
            Item("执行计划（Analyze 原文）…", ExplainAnalyzeRawAsync),
            Item("执行计划（原文）…", ExplainPlanRawAsync),
            Item("角色 / 仓库选择器", () => { ShowRoleWarehouseChooser(); return Task.CompletedTask; }),
            Item("执行计划缺失提示", ShowMissingPlanAsync),
            Item("浏览查询历史…", () => { BrowseQueryHistory(); return Task.CompletedTask; }),
            Item("工作区上下文", () => { ShowWorkspaceHint(); return Task.CompletedTask; }),
            Item("发送到输出客户端…", () => ChooseOutputClientAsync()),
            Item("输出内容在编辑器中打开…", () => { OpenOutputInEditor(CurrentOutputPayload()); return Task.CompletedTask; }),
            Item("重命名输出页签…", () => RenameOutputTabAsync()),
            Item("发送到工作区控制台", () => { SendQueryToWorkspaceConsole(); return Task.CompletedTask; }),
            Item("停止执行", () =>
            {
                if (_execution is null)
                {
                    SetStatus("当前没有正在执行的语句");
                    return Task.CompletedTask;
                }

                _execution.Cancel();
                SetStatus("正在停止执行…");
                return Task.CompletedTask;
            }),
            Item("放弃改动并回滚", RevertAndRollbackAsync),
            new Separator(),
            Item("上一条历史语句", () => { NavigateHistory(-1); return Task.CompletedTask; }),
            Item("下一条历史语句", () => { NavigateHistory(1); return Task.CompletedTask; }),
            new Separator(),
            Item("执行计划对比…", () =>
            {
                ComparePlans();
                return Task.CompletedTask;
            }));

        var refactor = Group(
            "重构",
            Item("重命名对象…", RenameObjectAtCaretAsync),
            Item("关键字转大写", () =>
            {
                ChangeKeywordCase(upper: true);
                return Task.CompletedTask;
            }),
            Item("关键字转小写", () =>
            {
                ChangeKeywordCase(upper: false);
                return Task.CompletedTask;
            }),
            Item("复制限定名", () =>
            {
                _ = CopyQualifiedNameAtCaretAsync();
                return Task.CompletedTask;
            }),
            Item("提取为参数…", () => { ParameterizeSelection(); return Task.CompletedTask; }),
            Item("还原参数字面量…", () => { UnparameterizeSelection(); return Task.CompletedTask; }));

        var data = Group(
            "数据源",
            Item("连接数据源…", ShowConnectAsync),
            Item("选择数据源或数据库…", () => ShowDatabasePickerAsync()),
            Item("编辑当前数据源…", EditCurrentConnectionAsync),
            Item("选择显示的 schema…", ChooseCurrentSchemasAsync),
            Item("刷新数据库列表", async () =>
            {
                await RefreshDatabaseListAsync();
                SetStatus("数据库列表已刷新");
            }),
            Item("重新载入结构", ReloadTreeAsync),
            new Separator(),
            Item("数据库图表…", ShowDiagramAsync),
            Item("变更集…", () => { ShowChangesetPanel(); return Task.CompletedTask; }),
            Item("数据源历史…", () => { ShowDataSourceHistoryPanel(); return Task.CompletedTask; }),
            Item("断开连接", DisconnectAsync),
            new Separator(),
            Item("导入 DDL 脚本…", () => { OpenSchemaImport(); return Task.CompletedTask; }),
            Item("SQL 方言…", () => { OpenSqlDialects(); return Task.CompletedTask; }),
            Item("SQL 解析作用域…", () => { OpenSqlResolutionScopes(); return Task.CompletedTask; }),
            Item("停用当前数据源", DeactivateCurrentAsync));

        var sessionsItem = Item("会话与锁…", () =>
        {
            SessionsWindow.ShowAsync(this, _session, _connectionName);
            return Task.CompletedTask;
        });
        sessionsItem.IsEnabled = _session?.Descriptor.Has(Capabilities.SessionMonitor) == true;

        var tools = Group(
            "工具",
            Item("设置…", () =>
            {
                ShowSettings();
                return Task.CompletedTask;
            }),
            Item("服务器状态…", () =>
            {
                var live = _session;
                if (live is null)
                {
                    SetStatus("尚未连接，无法查看服务器状态");
                    return Task.CompletedTask;
                }

                StatusWindow.For(live, live.Descriptor).Show(this);
                return Task.CompletedTask;
            }),
            sessionsItem,
            Item("数据库目录…", () =>
            {
                var live = _session;
                if (live is null)
                {
                    SetStatus("尚未连接，无法读取服务器目录");
                    return Task.CompletedTask;
                }

                CatalogWindow.ShowFor(live, this, InsertTextAtCaret);
                return Task.CompletedTask;
            }),
            new Separator(),
            Item("自定义动作…", () =>
            {
                DebugShowActions().Show(this);
                return Task.CompletedTask;
            }),
            Item("比较结构…", () =>
            {
                new SchemaCompareWindow(_host, text =>
                {
                    AddQueryTab();
                    _editor.Document.Replace(0, _editor.Document.TextLength, text);
                    _editor.Focus();
                }).Show(this);
                return Task.CompletedTask;
            }),
            Item("导出诊断包…", () =>
            {
                new DiagnosticsWindow().Show(this);
                return Task.CompletedTask;
            }),
            Item("收藏对象…", () => { ShowFavoritesToolWindow(); return Task.CompletedTask; }),
            Item("书签类型管理…", () => { ShowBookmarkTypeManagerPanel(); return Task.CompletedTask; }));

        var help = Group(
            "帮助",
            Item("快捷键…", () =>
            {
                new InfoWindow(
                    "快捷键",
                    "DataSurf 键位",
                    "F5            执行光标处语句\n" +
                    "Ctrl+Enter    执行光标处语句\n" +
                    "Ctrl+Shift+Enter  执行整个脚本\n" +
                    "Ctrl+Alt+L    格式化 SQL\n" +
                    "Ctrl+Alt+Shift+L  格式化选中/当前语句\n" +
                    "Ctrl+D        复制选中或当前行\n" +
                    "Ctrl+C        无选中时复制当前行\n" +
                    "Ctrl+Shift+K  删除当前行\n" +
                    "Alt+Up/Down   上移/下移当前行\n" +
                    "Ctrl+/        切换行注释\n" +
                    "Ctrl+Shift+/  切换块注释\n" +
                    "Ctrl+Shift+U  切换大小写\n" +
                    "Ctrl+Shift+J  合并行\n" +
                    "Ctrl+L        转到编辑器行\n" +
                    "Alt+Left      导航后退\n" +
                    "Alt+Right     导航前进\n" +
                    "F11           切换书签\n" +
                    "Ctrl+F11      下一个书签\n" +
                    "Ctrl+Shift+F11 上一个书签\n" +
                    "Ctrl+G        转到结果行\n" +
                    "Ctrl+Shift+T  恢复关闭的查询页\n" +
                    "Ctrl+Tab      下一个页签\n" +
                    "Ctrl+K        搜索对象和命令\n" +
                    "Ctrl+O        打开 SQL 文件\n" +
                    "Ctrl+S        保存\n" +
                    "Ctrl+Shift+H  本地历史\n" +
                    "Ctrl+Space    打开补全").ShowDialog(this);
                return Task.CompletedTask;
            }),
            Item("关于 DataSurf", () =>
            {
                var version = typeof(ShellWindow).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";
                new InfoWindow(
                    "关于 DataSurf",
                    "DataSurf " + version,
                    "跨平台数据库工作台\n\n" +
                    "PostgreSQL · SQLite · Redis\n" +
                    "Avalonia + FluentAvaloniaUI\n\n" +
                    "界面按 DataGrip 的日常操作路径组织：左侧对象树、\n" +
                    "中间 SQL 编辑器、下方结果网格、顶部数据源上下文。").ShowDialog(this);
                return Task.CompletedTask;
            }));

        var flyout = new MenuFlyout();
        flyout.Items.Add(file);
        flyout.Items.Add(navigate);
        flyout.Items.Add(edit);
        flyout.Items.Add(refactor);
        flyout.Items.Add(view);
        flyout.Items.Add(run);
        flyout.Items.Add(data);
        flyout.Items.Add(tools);
        flyout.Items.Add(help);

        var button = new Button
        {
            Classes = { "icon" },
            Content = Icons.View("menu", Tokens.Icon),
            Flyout = flyout,
        };
        ToolTip.SetTip(button, "主菜单");
        AutomationProperties.SetName(button, "主菜单");
        _menuButton = button;
        return button;
    }

    private MenuItem Item(string header, Func<Task> action)
    {
        var item = new MenuItem { Header = header };
        item.Click += async (_, _) => await action();
        return item;
    }

    private MenuItem CheckItem(string header, Func<bool> isChecked, Action toggle)
    {
        var item = new MenuItem { Header = header + (isChecked() ? "：开" : "：关") };
        item.Click += (_, _) => toggle();
        return item;
    }

    /// <summary>书签列表窗的展示选项子菜单：确认删除、双向滚动与按行分组。</summary>
    private MenuItem BuildBookmarkOptionsMenu()
    {
        var root = new MenuItem { Header = "书签列表选项" };
        root.Items.Add(CheckItem("删除前确认",
            () => _bookmarkOptions.AskBeforeDelete,
            () => _bookmarkOptions.AskBeforeDelete = !_bookmarkOptions.AskBeforeDelete));
        root.Items.Add(CheckItem("定位到源",
            () => _bookmarkOptions.AutoscrollToSource,
            () => _bookmarkOptions.AutoscrollToSource = !_bookmarkOptions.AutoscrollToSource));
        root.Items.Add(CheckItem("从源回写选中",
            () => _bookmarkOptions.AutoscrollFromSource,
            () => _bookmarkOptions.AutoscrollFromSource = !_bookmarkOptions.AutoscrollFromSource));
        root.Items.Add(CheckItem("按行分组",
            () => _bookmarkOptions.GroupByLine,
            () => _bookmarkOptions.GroupByLine = !_bookmarkOptions.GroupByLine));
        return root;
    }

    /// <summary>工具窗子菜单：把既有面板 / 浮层按工具窗口径挂出独立入口。</summary>
    private MenuItem BuildToolWindowMenu()
    {
        var root = new MenuItem { Header = "工具窗" };
        root.Items.Add(Item("对象详情", () => { ActivateObjectDetail(); return Task.CompletedTask; }));
        root.Items.Add(Item("文件大纲", () => { ActivateOutlinePanel(); return Task.CompletedTask; }));
        root.Items.Add(Item("执行历史", () => { ActivateHistoryPanel(); return Task.CompletedTask; }));
        root.Items.Add(Item("审计", () => { ActivateAuditPanel(); return Task.CompletedTask; }));
        root.Items.Add(Item("书签列表", () => { ActivateBookmarksList(); return Task.CompletedTask; }));
        root.Items.Add(Item("查找栏", () => { ActivateFindBar(); return Task.CompletedTask; }));
        root.Items.Add(Item("导航历史", () => { ActivateNavigationHistory(); return Task.CompletedTask; }));
        root.Items.Add(Item("切换器", () => { ActivateSwitcher(); return Task.CompletedTask; }));
        root.Items.Add(Item("命令搜索", () => { ActivateSearchPalette(); return Task.CompletedTask; }));
        root.Items.Add(Item("项目视图\tAlt+1", () => { ActivateProjectToolWindow(); return Task.CompletedTask; }));
        root.Items.Add(Item("结构树\tAlt+7", () => { ActivateStructureToolWindow(); return Task.CompletedTask; }));
        root.Items.Add(Item("数据源 / Services\tAlt+8", () => { ActivateServicesToolWindow(); return Task.CompletedTask; }));
        root.Items.Add(Item("运行 / 结果\tAlt+0", () => { ActivateRunToolWindow(); return Task.CompletedTask; }));
        root.Items.Add(Item("问题列表\tAlt+6", () => { ActivateProblemsViewToolWindow(); return Task.CompletedTask; }));
        root.Items.Add(Item("层次视图", () => { ActivateHierarchyToolWindow(); return Task.CompletedTask; }));
        return root;
    }

    /// <summary>自检回读：收集主菜单全部条目文案（含子菜单层级）。</summary>
    internal IReadOnlyList<string> MenuHeadersForTest()
    {
        var headers = new List<string>();
        CollectMenuHeaders(_menuButton?.Flyout as MenuFlyout, headers);
        return headers;
    }

    private static void CollectMenuHeaders(MenuFlyout? flyout, List<string> headers)
    {
        if (flyout is null)
        {
            return;
        }

        foreach (var item in flyout.Items)
        {
            CollectMenuHeaders(item as MenuItem, headers);
        }
    }

    private static void CollectMenuHeaders(MenuItem? item, List<string> headers)
    {
        if (item is null)
        {
            return;
        }

        var header = item.Header?.ToString();
        if (!string.IsNullOrEmpty(header))
        {
            headers.Add(header);
        }

        foreach (var child in item.Items)
        {
            CollectMenuHeaders(child as MenuItem, headers);
        }
    }

    private static int? DigitSlot(Key key) => key switch
    {
        Key.D1 => 1,
        Key.D2 => 2,
        Key.D3 => 3,
        Key.D4 => 4,
        Key.D5 => 5,
        Key.D6 => 6,
        Key.D7 => 7,
        Key.D8 => 8,
        Key.D9 => 9,
        _ => null,
    };

    private MenuItem BuildBookmarkSlotMenu()
    {
        var root = new MenuItem { Header = "编号书签" };
        var set = new MenuItem { Header = "设置书签" };
        var go = new MenuItem { Header = "跳到书签" };
        for (var slot = 1; slot <= 9; slot++)
        {
            var captured = slot;
            var setItem = new MenuItem { Header = "Ctrl+Shift+" + slot };
            setItem.Click += (_, _) => SetBookmarkSlot(captured);
            set.Items.Add(setItem);
            var goItem = new MenuItem { Header = "Ctrl+" + slot };
            goItem.Click += (_, _) => GoToBookmarkSlot(captured);
            go.Items.Add(goItem);
        }

        root.Items.Add(set);
        root.Items.Add(go);
        root.Items.Add(BuildBookmarkLetterMenu());
        root.Items.Add(new Separator());
        root.Items.Add(Item("编号书签列表…", () => { ShowBookmarkSlots(); return Task.CompletedTask; }));
        root.Items.Add(Item("清除编号书签", () => { ClearBookmarkSlots(); return Task.CompletedTask; }));
        return root;
    }

    private MenuItem TabNumberItem(int number)
    {
        var item = new MenuItem { Header = "第 " + number + " 个页签" };
        item.Click += (_, _) => GoToDocumentNumber(number);
        return item;
    }

    /// <summary>
    /// DataGrip 的眼睛按钮是“视图选项”，不是预览数据。
    /// 这里只放已经能工作的项：筛选、显示全部模式、全部折叠。
    /// </summary>
    private Button BuildViewOptionsButton()
    {
        var filter = new MenuItem { Header = "筛选…", Icon = Icons.View("filter", 14, Palette.Muted) };
        filter.Click += async (_, _) =>
        {
            var text = await PromptWindow.ShowAsync(
                this,
                "筛选对象",
                "包含文本",
                string.Empty,
                "筛选",
                "按对象名过滤结构树；取消不会改动。");
            if (text is null)
            {
                return;
            }

            var hits = _tree.ApplyFilter(text);
            SetStatus(text.Length == 0 ? "已清除筛选" : "筛选“" + text + "”：" + hits + " 项");
        };

        var clearFilter = new MenuItem { Header = "清除筛选", Icon = Icons.View("close", 14, Palette.Muted) };
        clearFilter.Click += (_, _) =>
        {
            _tree.ApplyFilter(string.Empty);
            SetStatus("已清除筛选");
        };

        var showAll = new MenuItem { Header = "显示全部模式", Icon = Icons.View("database", 14, Palette.Muted) };
        showAll.Click += async (_, _) =>
        {
            if (_session is null)
            {
                SetStatus("先连接一个数据源", error: true);
                return;
            }

            await ApplyHiddenSchemasAsync(Array.Empty<string>());
            SetStatus("已显示全部模式");
        };

        var collapse = new MenuItem { Header = "全部折叠", Icon = Icons.View("chevron-up", 14, Palette.Muted) };
        collapse.Click += (_, _) => _tree.CollapseAll();

        var button = new Button
        {
            Classes = { "icon" },
            Content = IconWithCorner("view", "chevron-down", Palette.Muted, 6),
            Flyout = new MenuFlyout
            {
                Items =
                {
                    filter,
                    clearFilter,
                    new Separator(),
                    showAll,
                    collapse,
                },
            },
        };
        ToolTip.SetTip(button, "视图选项");
        return button;
    }

    private MenuItem BuildSqlTemplateMenu()
    {
        var root = new MenuItem { Header = "SQL 模板" };
        foreach (var group in SqlTemplates.All.GroupBy(static template => template.Category))
        {
            var category = new MenuItem { Header = group.Key };
            foreach (var template in group)
            {
                var captured = template;
                var item = new MenuItem { Header = captured.Title };
                item.Click += (_, _) => InsertSqlTemplate(captured);
                category.Items.Add(item);
            }

            root.Items.Add(category);
        }

        return root;
    }

    private MenuItem BuildTextTransformMenu()
    {
        var root = new MenuItem { Header = "批量文本" };
        foreach (var group in TextTransformCatalog.All.GroupBy(static transform => transform.Category))
        {
            var category = new MenuItem { Header = group.Key };
            foreach (var transform in group)
            {
                var captured = transform;
                var item = new MenuItem { Header = captured.Title };
                item.Click += (_, _) => ApplyTextTransform(captured);
                category.Items.Add(item);
            }

            root.Items.Add(category);
        }

        return root;
    }
}
