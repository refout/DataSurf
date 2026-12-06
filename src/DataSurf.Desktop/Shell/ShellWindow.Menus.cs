using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using DataSurf.Abstractions;
using DataSurf.Desktop.Localization;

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
            Ui.T("Export Results"),
            Item("CSV…", () => ExportAsync("csv")),
            Item(Ui.T("Excel Workbook…"), () => ExportAsync("xlsx")),
            Item("JSON…", () => ExportAsync("json")),
            Item(Ui.T("INSERT Statement…"), () => ExportAsync("insert")));

        var file = Group(
            Ui.T("File"),
            Item(Ui.T("New Query Console"), () =>
            {
                AddQueryTab();
                return Task.CompletedTask;
            }),
            Item(Ui.T("Open Console"), () => { OpenConsole(); return Task.CompletedTask; }),
            Item(Ui.T("New Empty Console"), () => { OpenConsoleNew(); return Task.CompletedTask; }),
            Item(Ui.T("New Console for Query"), () => { OpenConsoleNewGenerate(); return Task.CompletedTask; }),
            Item(Ui.T("Open Console from Path…"), OpenConsoleInPathPickerAsync),
            Item(Ui.T("Open Console for Any Data Source…"), OpenConsoleAnyAsync),
            Item(Ui.Menu("Open SQL File…", "Ctrl+O"), OpenFileAsync),
            Item(Ui.Menu("Save", "Ctrl+S"), () => SaveFileAsync(saveAs: false)),
            Item(Ui.T("Save As…"), () => SaveFileAsync(saveAs: true)),
            Item(Ui.T("Save All"), SaveAllAsync),
            Item(Ui.T("Reload from Disk"), ReloadFileFromDiskAsync),
            new Separator(),
            Item(Ui.T("Copy File Path"), () => { _ = CopyFilePathAsync(); return Task.CompletedTask; }),
            Item(Ui.T("Reveal in File Explorer"), () => { RevealFileInExplorer(); return Task.CompletedTask; }),
            Item(Ui.T("Duplicate Current Document"), () => { DuplicateCurrentDocument(); return Task.CompletedTask; }),
            Item(Ui.T("New Query Console from Clipboard"), () => { _ = NewQueryFromClipboardAsync(); return Task.CompletedTask; }),
            new Separator(),
            Item(Ui.Menu("Local History…", "Ctrl+Shift+H"), ShowFileHistoryAsync),
            Item(Ui.T("Editor Local History…"), () => { ShowLocalHistory(); return Task.CompletedTask; }),
            export,
            new Separator(),
            Item(Ui.Menu("Reopen Closed Console", "Ctrl+Shift+T"), () => { ReopenClosedDocument(); return Task.CompletedTask; }),
            Item(Ui.Menu("Next Tab", "Ctrl+Tab"), () => { CycleDocument(1); return Task.CompletedTask; }),
            Item(Ui.Menu("Previous Tab", "Ctrl+Shift+Tab"), () => { CycleDocument(-1); return Task.CompletedTask; }),
            Item(Ui.T("Rename Current Tab…"), () => RenameActiveTabAsync()),
            Item(Ui.T("Close Tabs to the Right"), () => { CloseDocumentsToRight(); return Task.CompletedTask; }),
            Item(Ui.T("Close Tabs to the Left"), () => { CloseDocumentsToLeft(); return Task.CompletedTask; }),
            Item(Ui.T("Close Unmodified Tabs"), () => { CloseUnmodifiedDocuments(); return Task.CompletedTask; }),
            Item(Ui.T("Close Duplicate Tabs"), () => { CloseDuplicateDocuments(); return Task.CompletedTask; }),
            Item(Ui.T("Sort Tabs by Title"), () => { SortDocumentsByTitle(); return Task.CompletedTask; }),
            Item(Ui.T("Move Tab Left"), () => { MoveCurrentDocument(-1); return Task.CompletedTask; }),
            Item(Ui.T("Move Tab Right"), () => { MoveCurrentDocument(1); return Task.CompletedTask; }),
            Item(Ui.T("First Tab"), () => { GoToFirstDocument(); return Task.CompletedTask; }),
            Item(Ui.T("Last Tab"), () => { GoToLastDocument(); return Task.CompletedTask; }),
            Item(Ui.T("Next Modified Tab"), () => { CycleModifiedDocument(1); return Task.CompletedTask; }),
            Item(Ui.T("Previous Modified Tab"), () => { CycleModifiedDocument(-1); return Task.CompletedTask; }),
            new MenuItem
            {
                Header = Ui.T("Go to Tab"),
                Items =
                {
                    TabNumberItem(1), TabNumberItem(2), TabNumberItem(3), TabNumberItem(4), TabNumberItem(5),
                    TabNumberItem(6), TabNumberItem(7), TabNumberItem(8), TabNumberItem(9),
                },
            },
            Item(Ui.T("Pin / Unpin Tab"), () => { TogglePinnedDocument(); return Task.CompletedTask; }),
            Item(Ui.T("Pin All Tabs"), () => { PinAllDocuments(true); return Task.CompletedTask; }),
            Item(Ui.T("Unpin All Tabs"), () => { PinAllDocuments(false); return Task.CompletedTask; }),
            Item(Ui.T("Rename Tab…"), () => { _ = RenameCurrentDocumentAsync(); return Task.CompletedTask; }),
            Item(Ui.T("Move Tab to Front"), () => { MoveCurrentDocumentToEdge(last: false); return Task.CompletedTask; }),
            Item(Ui.T("Move Tab to End"), () => { MoveCurrentDocumentToEdge(last: true); return Task.CompletedTask; }),
            Item(Ui.T("Copy Tab Title"), () => { _ = CopyTabTitleAsync(); return Task.CompletedTask; }),
            Item(Ui.T("Close Other Tabs"), () => { CloseOtherDocuments(); return Task.CompletedTask; }),
            Item(Ui.T("Close All Tabs"), () => { CloseAllDocuments(); return Task.CompletedTask; }),
            Item(Ui.T("Close Current Tab"), () =>
            {
                if (_docOrder.Count > 0)
                {
                    CloseDocument(Math.Clamp(_docTabs.SelectedIndex, 0, _docOrder.Count - 1));
                }

                return Task.CompletedTask;
            }),
            Item(Ui.T("Exit"), () =>
            {
                Close();
                return Task.CompletedTask;
            }));

        var navigate = Group(
            Ui.T("Navigate"),
            Item(Ui.Menu("Back", "Alt+Left"), () => { NavigateBack(); return Task.CompletedTask; }),
            Item(Ui.Menu("Forward", "Alt+Right"), () => { NavigateForward(); return Task.CompletedTask; }),
            Item(Ui.T("Navigation History…"), () => { ShowNavigationHistory(); return Task.CompletedTask; }),
            Item(Ui.T("Clear Navigation History"), () => { ClearNavigationHistory(); return Task.CompletedTask; }),
            Item(Ui.T("Last Edit Location"), () => { GoToLastEdit(); return Task.CompletedTask; }),
            new Separator(),
            Item(Ui.Menu("Toggle Bookmark", "F11"), () => { ToggleBookmark(); return Task.CompletedTask; }),
            Item(Ui.Menu("Next Bookmark", "Ctrl+F11"), () => { GoToAdjacentBookmark(forward: true); return Task.CompletedTask; }),
            Item(Ui.Menu("Previous Bookmark", "Ctrl+Shift+F11"), () => { GoToAdjacentBookmark(forward: false); return Task.CompletedTask; }),
            Item(Ui.T("Bookmarks List…"), () => { ShowBookmarks(); return Task.CompletedTask; }),
            Item(Ui.T("Clear Bookmarks in Current File"), () => { ClearBookmarks(); return Task.CompletedTask; }),
            BuildBookmarkSlotMenu(),
            Item(Ui.T("Mnemonic Bookmark…"), () => { ShowMnemonicBookmark(); return Task.CompletedTask; }),
            Item(Ui.T("Bookmark Slots List…"), () => { ShowBookmarksListView(); return Task.CompletedTask; }),
            Item(Ui.T("New Bookmark"), () => { CreateBookmarkOnCaret(); return Task.CompletedTask; }),
            Item(Ui.T("Assign Next Bookmark Slot"), () => { AddAnotherBookmarkSlot(); return Task.CompletedTask; }),
            Item(Ui.T("Bookmark All Open Tabs"), () => { BookmarkOpenTabs(); return Task.CompletedTask; }),
            BuildBookmarkOptionsMenu(),
            new Separator(),
            Item(Ui.T("Switcher…"), () => { OpenSwitcher(); return Task.CompletedTask; }),
            Item(Ui.T("Switcher Next"), () => { SwitcherForward(); return Task.CompletedTask; }),
            Item(Ui.T("Switcher Previous"), () => { SwitcherBackward(); return Task.CompletedTask; }),
            Item(Ui.T("Cycle Next Item"), () => { SwitcherIterate(); return Task.CompletedTask; }),
            CheckItem(Ui.T("Show Modified Only"), () => _switcher.ChangedOnly, () => ToggleSwitcherChangedOnly()),
            Item(Ui.T("Next Candidate Group"), () => { SearchMoveToGroup(true); return Task.CompletedTask; }),
            Item(Ui.T("Previous Candidate Group"), () => { SearchMoveToGroup(false); return Task.CompletedTask; }),
            Item(Ui.T("Next Candidate Tab"), () => { SearchCycleTab(true); return Task.CompletedTask; }),
            Item(Ui.T("Previous Candidate Tab"), () => { SearchCycleTab(false); return Task.CompletedTask; }),
            Item(Ui.T("Global Search Toolbar"), () => { OpenSearchEverywhereToolbar(); return Task.CompletedTask; }),
            Item(Ui.T("Find Usages in File"), () => { ShowOccurrencesInFile(); return Task.CompletedTask; }),
            Item(Ui.T("Highlight Usages in File"), () => { HighlightUsageInFile(); return Task.CompletedTask; }),
            new Separator(),
            Item(Ui.T("Next Error"), () => { GotoNextErrorAction(); return Task.CompletedTask; }),
            Item(Ui.T("Previous Error"), () => { GotoPreviousErrorAction(); return Task.CompletedTask; }),
            new Separator(),
            Item(Ui.T("Next Statement"), () => { GoToAdjacentStatement(forward: true); return Task.CompletedTask; }),
            Item(Ui.T("Previous Statement"), () => { GoToAdjacentStatement(forward: false); return Task.CompletedTask; }),
            Item(Ui.T("Next Blank Line"), () => { GoToAdjacentBlankLine(forward: true); return Task.CompletedTask; }),
            Item(Ui.T("Previous Blank Line"), () => { GoToAdjacentBlankLine(forward: false); return Task.CompletedTask; }),
            Item(Ui.T("First Line in Document"), () => { GoToDocumentEdge(last: false); return Task.CompletedTask; }),
            Item(Ui.T("Last Line in Document"), () => { GoToDocumentEdge(last: true); return Task.CompletedTask; }),
            new Separator(),
            Item(Ui.T("Select Current Word"), () => { SelectCurrentWord(); return Task.CompletedTask; }),
            Item(Ui.T("Extend Selection"), () => { ExpandSelection(); return Task.CompletedTask; }),
            Item(Ui.T("Shrink Selection"), () => { ShrinkSelection(); return Task.CompletedTask; }),
            Item(Ui.T("Next Occurrence"), () => { GoToAdjacentOccurrence(forward: true); return Task.CompletedTask; }),
            Item(Ui.T("Previous Occurrence"), () => { GoToAdjacentOccurrence(forward: false); return Task.CompletedTask; }));

        var edit = Group(
            Ui.T("Edit"),
            Item(Ui.Menu("Undo", "Ctrl+Z"), () =>
            {
                _editor.Undo();
                return Task.CompletedTask;
            }),
            Item(Ui.Menu("Redo", "Ctrl+Y"), () =>
            {
                _editor.Redo();
                return Task.CompletedTask;
            }),
            new Separator(),
            Item(Ui.Menu("Cut", "Ctrl+X"), () =>
            {
                _editor.Cut();
                return Task.CompletedTask;
            }),
            Item(Ui.Menu("Copy", "Ctrl+C"), () =>
            {
                _editor.Copy();
                return Task.CompletedTask;
            }),
            Item(Ui.Menu("Paste", "Ctrl+V"), () =>
            {
                _editor.Paste();
                return Task.CompletedTask;
            }),
            Item(Ui.Menu("Select All", "Ctrl+A"), () =>
            {
                _editor.SelectAll();
                return Task.CompletedTask;
            }),
            new Separator(),
            Item(Ui.Menu("Find…", "Ctrl+F"), () =>
            {
                ShowFind(replace: false);
                return Task.CompletedTask;
            }),
            Item(Ui.Menu("Replace…", "Ctrl+H"), () =>
            {
                ShowFind(replace: true);
                return Task.CompletedTask;
            }),
            Item(Ui.Menu("Find Next", "F3"), () =>
            {
                FindNext(forward: true);
                return Task.CompletedTask;
            }),
            Item(Ui.Menu("Find Previous", "Shift+F3"), () =>
            {
                FindNext(forward: false);
                return Task.CompletedTask;
            }),
            new Separator(),
            Item(Ui.Menu("Format SQL", "Ctrl+Alt+L"), () =>
            {
                FormatSql();
                return Task.CompletedTask;
            }),
            BuildSqlTemplateMenu(),
            BuildTextTransformMenu(),
            new MenuItem
            {
                Header = Ui.T("Line Operations"),
                Items =
                {
                    Item(Ui.Menu("Duplicate Selection or Line", "Ctrl+D"), () => { DuplicateSelectionOrLine(); return Task.CompletedTask; }),
                    Item(Ui.Menu("Delete Current Line", "Ctrl+Shift+K"), () => { DeleteCurrentLine(); return Task.CompletedTask; }),
                    Item(Ui.Menu("Move Line Up", "Alt+Up"), () => { MoveCurrentLine(up: true); return Task.CompletedTask; }),
                    Item(Ui.Menu("Move Line Down", "Alt+Down"), () => { MoveCurrentLine(up: false); return Task.CompletedTask; }),
                    Item(Ui.Menu("Insert Line Below", "Shift+Enter"), () => { InsertLineBelow(); return Task.CompletedTask; }),
                    Item(Ui.Menu("Insert Line Above", "Ctrl+Alt+Enter"), () => { InsertLineAbove(); return Task.CompletedTask; }),
                    Item(Ui.Menu("Delete to Line End", "Ctrl+Shift+Delete"), () => { DeleteToLineEnd(); return Task.CompletedTask; }),
                    new Separator(),
                    Item(Ui.Menu("Toggle Line Comment", "Ctrl+/"), () => { ToggleLineComment(); return Task.CompletedTask; }),
                    Item(Ui.T("Insert Timestamp"), () => { InsertTimestamp(); return Task.CompletedTask; }),
                    new Separator(),
                    Item(Ui.Menu("Go to Line…", "Ctrl+L"), () => { _ = GoToEditorLineAsync(); return Task.CompletedTask; }),
                },
            },
            new MenuItem
            {
                Header = Ui.T("Statement"),
                Items =
                {
                    Item(Ui.T("Select Current Statement"), () => { SelectCurrentStatement(); return Task.CompletedTask; }),
                    Item(Ui.T("Copy Current Statement"), () => { _ = CopyCurrentStatementAsync(); return Task.CompletedTask; }),
                    Item(Ui.Menu("Format Current Statement", "Ctrl+Alt+Shift+L"), () => { FormatSelectionOrStatement(); return Task.CompletedTask; }),
                },
            },
            new MenuItem
            {
                Header = Ui.T("Text Operations"),
                Items =
                {
                    Item(Ui.Menu("Copy Current Line", "Ctrl+C（无选中）"), () => { _ = CopyCurrentLineAsync(); return Task.CompletedTask; }),
                    Item(Ui.Menu("Toggle Block Comment", "Ctrl+Shift+/"), () => { ToggleBlockComment(); return Task.CompletedTask; }),
                    Item(Ui.Menu("Toggle Case", "Ctrl+Shift+U"), () => { ToggleCase(); return Task.CompletedTask; }),
                    Item(Ui.Menu("Join Lines", "Ctrl+Shift+J"), () => { JoinLines(); return Task.CompletedTask; }),
                    Item(Ui.T("Split Line at Cursor"), () => { ConsoleSplitLine(); return Task.CompletedTask; }),
                    Item(Ui.T("Selection to JSON"), () => { ShowSelectionAsJson(); return Task.CompletedTask; }),
                    Item(Ui.T("Fold Similar Lines"), () => { FoldLinesLikeThis(); return Task.CompletedTask; }),
                    Item(Ui.T("Sort Selected Lines Alphabetically"), () => { SortSelectedLines(); return Task.CompletedTask; }),
                    Item(Ui.T("Sort Selected Lines Descending"), () => { SortSelectedLines(descending: true); return Task.CompletedTask; }),
                    Item(Ui.T("Remove Duplicate Selected Lines"), () => { RemoveDuplicateLines(); return Task.CompletedTask; }),
                    Item(Ui.T("Remove Consecutive Duplicate Lines"), () => { RemoveConsecutiveDuplicateLines(); return Task.CompletedTask; }),
                    Item(Ui.T("Append Comma to Selected Lines"), () => { AppendToSelectedLines(","); return Task.CompletedTask; }),
                    Item(Ui.T("Append Semicolon to Selected Lines"), () => { AppendToSelectedLines(";"); return Task.CompletedTask; }),
                    Item(Ui.T("Quote Selected Lines as SQL String"), () => { QuoteSelectedLines(); return Task.CompletedTask; }),
                    Item(Ui.T("To snake_case"), () => { ToSnakeCase(); return Task.CompletedTask; }),
                    Item(Ui.T("To UPPER_SNAKE"), () => { ToUpperSnakeCase(); return Task.CompletedTask; }),
                    Item(Ui.T("To camelCase"), () => { ToCamelCase(); return Task.CompletedTask; }),
                    Item(Ui.T("Escape SQL Single Quotes"), () => { EscapeSqlText(); return Task.CompletedTask; }),
                    Item(Ui.T("Unescape SQL Single Quotes"), () => { UnescapeSqlText(); return Task.CompletedTask; }),
                    Item(Ui.T("Trim Leading Whitespace"), () => { TrimLeadingWhitespace(); return Task.CompletedTask; }),
                    Item(Ui.T("Collapse Blank Lines"), () => { CollapseBlankLines(); return Task.CompletedTask; }),
                    Item(Ui.T("Toggle LF / CRLF"), () => { ToggleLineEndings(); return Task.CompletedTask; }),
                    Item(Ui.T("Tabs to Spaces"), () => { TabsToSpaces(); return Task.CompletedTask; }),
                    Item(Ui.T("Spaces to Tabs"), () => { SpacesToTabs(); return Task.CompletedTask; }),
                    Item(Ui.T("Reverse Selected Lines"), () => { ReverseSelectedLines(); return Task.CompletedTask; }),
                    Item(Ui.T("Delete Blank Lines"), () => { DeleteBlankLines(); return Task.CompletedTask; }),
                    Item(Ui.T("Trim Trailing Whitespace"), () => { TrimTrailingWhitespace(); return Task.CompletedTask; }),
                    new Separator(),
                    Item(Ui.Menu("Indent Selection", "Ctrl+]"), () => { IndentSelection(outdent: false); return Task.CompletedTask; }),
                    Item(Ui.Menu("Outdent Selection", "Ctrl+["), () => { IndentSelection(outdent: true); return Task.CompletedTask; }),
                    Item(Ui.Menu("Select Current Line", "Alt+L"), () => { SelectCurrentLine(); return Task.CompletedTask; }),
                    Item(Ui.T("Duplicate Line Above"), () => { DuplicateLineAbove(); return Task.CompletedTask; }),
                    Item(Ui.Menu("Go to Matching Bracket", "Ctrl+Shift+M"), () => { GoToMatchingBracket(); return Task.CompletedTask; }),
                },
            },
            Item(Ui.Menu("Search…", "Ctrl+K"), () =>
            {
                OpenSearch();
                return Task.CompletedTask;
            }),
            Item(Ui.Menu("Find Object…", "Ctrl+Alt+O"), () => ObjectSearchWindow.ShowAsync(this, _session)),
            Item(Ui.T("Full-Text Search Across Objects…"), () => { OpenFullTextSearch(); return Task.CompletedTask; }),
            Item(Ui.T("Locate in Structure Tree"), () => { _ = ScrollFromEditorAsync(); return Task.CompletedTask; }),
            new Separator(),
            Item(Ui.T("Set as Baseline"), () =>
            {
                CaptureBaseline();
                return Task.CompletedTask;
            }),
            Item(Ui.T("Compare with Baseline…"), () =>
            {
                CompareWithBaseline();
                return Task.CompletedTask;
            }),
            Item(Ui.T("Clear Baseline"), () =>
            {
                _baselineResult = null;
                _baselineLabel = string.Empty;
                SetStatus("已清除比较基准");
                return Task.CompletedTask;
            }));

        _showObjectDetail.Header = Ui.T("Object Details");
        _showObjectDetail.ToggleType = MenuItemToggleType.CheckBox;
        _showObjectDetail.IsChecked = false;
        _showObjectDetail.Click += (_, _) => ToggleObjectPanel();

        _showOutline.Header = Ui.T("File Outline");
        _showOutline.ToggleType = MenuItemToggleType.CheckBox;
        _showOutline.IsChecked = false;
        _showOutline.Click += (_, _) => ToggleOutlinePanel();

        _showHistory.Header = Ui.T("Execution History");
        _showHistory.ToggleType = MenuItemToggleType.CheckBox;
        _showHistory.IsChecked = false;
        _showHistory.Click += (_, _) => ToggleHistoryPanel();

        _showAudit.Header = Ui.T("Audit");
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

        _themeItem.Header = Ui.T("Light Theme");
        _themeItem.ToggleType = MenuItemToggleType.CheckBox;
        _themeItem.IsChecked = _settings.ThemeMode.Equals("light", StringComparison.OrdinalIgnoreCase);
        _themeItem.Click += (_, _) => ToggleTheme();

        var view = Group(
            Ui.T("View"),
            _showObjectDetail,
            _showOutline,
            _showHistory,
            _showAudit,
            BuildToolWindowMenu(),
            new Separator(),
            Item(Ui.T("Show Results"), () =>
            {
                ShowResultTab(ResultTab.Data);
                return Task.CompletedTask;
            }),
            Item(Ui.T("Show Output"), () =>
            {
                ShowResultTab(ResultTab.Output);
                return Task.CompletedTask;
            }),
            Item(Ui.T("Show Query Plan"), () =>
            {
                ShowResultTab(ResultTab.Plan);
                return Task.CompletedTask;
            }),
            Item(Ui.T("DBMS Output Panel"), () => { ShowDbmsOutput(); return Task.CompletedTask; }),
            Item(Ui.T("Clear Output"), () => { ClearConsoleOutput(); return Task.CompletedTask; }),
            ShortenTabTitlesMenuItem(),
            Item(Ui.T("Minimize / Expand Result Area"), () =>
            {
                ToggleResultCollapsed();
                return Task.CompletedTask;
            }),
            new Separator(),
            _themeItem,
            Item(Ui.T("Show / Hide Line Numbers"), () => { ToggleLineNumbers(); return Task.CompletedTask; }),
            Item(Ui.T("Highlight Current Line"), () => { ToggleCurrentLineHighlight(); return Task.CompletedTask; }),
            Item(Ui.Menu("Zoom Editor In", "Ctrl+="), () => { ZoomEditor(1); return Task.CompletedTask; }),
            Item(Ui.Menu("Zoom Editor Out", "Ctrl+-"), () => { ZoomEditor(-1); return Task.CompletedTask; }),
            Item(Ui.Menu("Reset Editor Zoom", "Ctrl+0"), () => { ResetEditorZoom(); return Task.CompletedTask; }),
            new Separator(),
            Item(Ui.T("Value Distribution…"), () => { ShowFrequencyWindow(); return Task.CompletedTask; }),
            Item(Ui.T("Copy Value Distribution"), () => { _ = CopyFrequencyAsync(); return Task.CompletedTask; }),
            Item(Ui.T("Transpose Result…"), () => { ShowTransposeWindow(); return Task.CompletedTask; }),
            Item(Ui.T("Copy Transposed TSV"), () => { _ = CopyTransposeAsync(); return Task.CompletedTask; }),
            Item(Ui.T("Go to Next NULL"), () => { ActiveGrid.GoToAdjacentNull(forward: true, nonNull: false); return Task.CompletedTask; }),
            Item(Ui.T("Go to Previous NULL"), () => { ActiveGrid.GoToAdjacentNull(forward: false, nonNull: false); return Task.CompletedTask; }),
            Item(Ui.T("Go to Next Non-NULL"), () => { ActiveGrid.GoToAdjacentNull(forward: true, nonNull: true); return Task.CompletedTask; }),
            Item(Ui.T("Go to Previous Non-NULL"), () => { ActiveGrid.GoToAdjacentNull(forward: false, nonNull: true); return Task.CompletedTask; }),
            Item(Ui.T("First Value in Column"), () => { ActiveGrid.GoToColumnEdge(last: false); return Task.CompletedTask; }),
            Item(Ui.T("Last Value in Column"), () => { ActiveGrid.GoToColumnEdge(last: true); return Task.CompletedTask; }),
            Item(Ui.T("Copy Unique Column Values"), () => { _ = CopyGridTextAsync(ActiveGrid.UniqueValuesText(), "已复制唯一值"); return Task.CompletedTask; }),
            Item(Ui.T("Copy Non-Null Column Values"), () => { _ = CopyGridTextAsync(ActiveGrid.NonNullValuesText(), "已复制非空值"); return Task.CompletedTask; }),
            Item(Ui.T("Copy NULL Row Numbers"), () => { _ = CopyGridTextAsync(ActiveGrid.NullRowNumbersText(), "已复制 NULL 行号"); return Task.CompletedTask; }),
            new Separator(),
            Item(Ui.T("Find in Results…"), () => { _ = FindInGridAsync(); return Task.CompletedTask; }),
            Item(Ui.T("Find Next"), () => { FindNextInGrid(); return Task.CompletedTask; }),
            Item(Ui.T("Record View…"), () => { GridRecordWindow.ShowFor(ActiveGrid, this); return Task.CompletedTask; }),
            Item(Ui.T("Chart View…"), () => { GridChartWindow.ShowFor(ActiveGrid, this); return Task.CompletedTask; }),
            Item(Ui.T("Transpose View…"), () => { GridTransposeWindow.ShowFor(ActiveGrid, this); return Task.CompletedTask; }),
            Item(Ui.T("Reset View"), () => { ActiveGrid.ResetView(); return Task.CompletedTask; }),
            Item(Ui.T("Columns…"), () => { GridColumnsWindow.ShowFor(ActiveGrid, this); return Task.CompletedTask; }),
            Item(Ui.T("Maximize Current Cell…"), () => { ShowCurrentCell(); return Task.CompletedTask; }),
            Item(Ui.T("Close Cell Viewer"), () => { CloseCellTextViewer(); return Task.CompletedTask; }),
            Item(Ui.T("Open Cell in Editor…"), () =>
            {
                if (ActiveGrid.TryGetCurrentCell(out var column, out var value))
                {
                    ShowTextInEditor(column, System.Convert.ToString(value) ?? "NULL");
                }

                return Task.CompletedTask;
            }),
            Item(Ui.T("Compare Current Cell…"), () =>
            {
                if (ActiveGrid.TryGetCurrentCellText(out var column, out var text))
                {
                    _ = CompareCurrentCellAsync(column, text);
                }

                return Task.CompletedTask;
            }),
            Item(Ui.T("Rename Current Column…"), () =>
            {
                var index = ActiveGrid.CurrentOutputColumn;
                if (index >= 0)
                {
                    _ = RenameGridColumnAsync(index, ActiveGrid.DisplayColumnNameAt(index));
                }

                return Task.CompletedTask;
            }),
            Item(Ui.T("Save Cell As…"), () => { _ = SaveCurrentCellAsync(); return Task.CompletedTask; }),
            Item(Ui.T("Pin Current Column"), () => { SetStatus(ActiveGrid.PinCurrentColumn() ? "已固定当前列" : "没有可固定的列"); return Task.CompletedTask; }),
            Item(Ui.T("Unpin All Columns"), () => { ActiveGrid.UnpinAllColumns(); SetStatus("已取消列固定"); return Task.CompletedTask; }),
            new MenuItem
            {
                Header = Ui.T("Paging"),
                Items =
                {
                    Item(Ui.T("First Page"), () => { ActiveGrid.GoToPage(1); SetStatus(ActiveGrid.PageStatus()); return Task.CompletedTask; }),
                    Item(Ui.T("Previous Page"), () => { ActiveGrid.GoToPage(ActiveGrid.CurrentPage - 1); SetStatus(ActiveGrid.PageStatus()); return Task.CompletedTask; }),
                    Item(Ui.T("Next Page"), () => { ActiveGrid.GoToPage(ActiveGrid.CurrentPage + 1); SetStatus(ActiveGrid.PageStatus()); return Task.CompletedTask; }),
                    Item(Ui.T("Last Page"), () => { ActiveGrid.GoToPage(ActiveGrid.PageCount); SetStatus(ActiveGrid.PageStatus()); return Task.CompletedTask; }),
                    Item(Ui.T("Paging Status"), () => { SetStatus(ActiveGrid.PageStatus()); return Task.CompletedTask; }),
                },
            },
            Item(Ui.T("Preview DML…"), () => { ShowEditDmlPreview(); return Task.CompletedTask; }),
            Item(Ui.T("Reload Result Query"), ReloadCurrentResultAsync),
            Item(Ui.T("Restore Original Column Order"), () => { ActiveGrid.RestoreOriginalOrder(); return Task.CompletedTask; }),
            Item(Ui.T("Unpin Current Column"), () => { ActiveGrid.UnpinSelectedColumn(); return Task.CompletedTask; }),
            Item(Ui.T("Clear Current Cell Edits"), () => { ActiveGrid.ClearCurrentCellEdit(); return Task.CompletedTask; }),
            Item(Ui.T("Filter by Column…"), () => PromptColumnConditionAsync(ActiveGrid.CurrentOutputColumn)),
            Item(Ui.T("Show / Hide Filter Row"), () => { ActiveGrid.FilterRowVisible = !ActiveGrid.FilterRowVisible; return Task.CompletedTask; }),
            Item(Ui.T("Set NULL (Preview UPDATE)"), () => { PreviewSetCurrentCellAsync(null); return Task.CompletedTask; }),
            Item(Ui.T("Set Default Value (Preview UPDATE)"), () => { PreviewSetCurrentCellAsync(DefaultCellValue.Instance); return Task.CompletedTask; }),
            Item(Ui.T("Commit Changes and End Transaction"), SubmitAndCommitAsync),
            Item(Ui.T("Open Result Query in Editor and Execute"), OpenAndExecuteResultSetQueryAsync),
            Item(Ui.T("Highlight Result Query in Editor"), () => { HighlightResultSetQuery(); return Task.CompletedTask; }),
            Item(Ui.T("Copy Column Names and Types"), () => { _ = CopyGridTextAsync(ActiveGrid.ColumnNamesAndTypesText(), "已复制列名与类型"); return Task.CompletedTask; }),
            Item(Ui.T("Copy Result Query"), () => { _ = CopyGridTextAsync(_lastSql, "已复制结果查询"); return Task.CompletedTask; }),
            Item(Ui.T("Show Result Query…"), () =>
            {
                new InfoWindow(Ui.T("Result Query"), Ui.T("Result Query Sql Description"), string.IsNullOrWhiteSpace(_lastSql) ? Ui.T("No Execution Record") : _lastSql).ShowDialog(this);
                return Task.CompletedTask;
            }),
            Item(Ui.T("Copy Paging SQL"), () =>
            {
                _ = CopyGridTextAsync(_pagingLastPageSql ?? string.Empty, string.IsNullOrWhiteSpace(_pagingLastPageSql) ? "当前没有分页 SQL" : "已复制分页 SQL");
                return Task.CompletedTask;
            }),
            Item(Ui.T("Show Paging SQL…"), () =>
            {
                new InfoWindow(Ui.T("Paging SQL"), Ui.T("Paging Sql Description"), string.IsNullOrWhiteSpace(_pagingLastPageSql) ? Ui.T("No Paging Sql") : _pagingLastPageSql).ShowDialog(this);
                return Task.CompletedTask;
            }),
            BuildGridBulkMenu(),
            BuildGridMoreMenu(),
            Item(Ui.T("Expand All"), () =>
            {
                _tree.SetExpanded(true);
                return Task.CompletedTask;
            }),
            Item(Ui.T("Collapse All"), () =>
            {
                _tree.SetExpanded(false);
                return Task.CompletedTask;
            }));

        var run = Group(
            Ui.T("Run"),
            Item(Ui.Menu("Execute Statement at Caret", "F5"), ExecuteAsync),
            Item(Ui.T("Execute Selection / Multiline Statement"), ExecuteMultilineAsync),
            Item(Ui.T("Execute Caret Statement Plain"), ExecuteCaretPlainAsync),
            Item(Ui.T("Execute Selection"), ExecuteSelectionAsync),
            Item(Ui.T("Execute Snippet"), ExecuteSnippetAsync),
            Item(Ui.T("Execute Whole Script"), ExecuteScriptAsync),
            Item(Ui.T("Explain Plan…"), ExplainAsync),
            Item(Ui.T("Explain Plan (Analyze + Buffers)…"), ExplainAnalyzeAsync),
            Item(Ui.T("Explain Plan (Analyze Raw)…"), ExplainAnalyzeRawAsync),
            Item(Ui.T("Explain Plan (Raw)…"), ExplainPlanRawAsync),
            Item(Ui.T("Role / Warehouse Chooser"), () => { ShowRoleWarehouseChooser(); return Task.CompletedTask; }),
            Item(Ui.T("Missing Plan Hint"), ShowMissingPlanAsync),
            Item(Ui.T("Browse Query History…"), () => { BrowseQueryHistory(); return Task.CompletedTask; }),
            Item(Ui.T("Workspace Context"), () => { ShowWorkspaceHint(); return Task.CompletedTask; }),
            Item(Ui.T("Send to Output Client…"), () => ChooseOutputClientAsync()),
            Item(Ui.T("Open Output in Editor…"), () => { OpenOutputInEditor(CurrentOutputPayload()); return Task.CompletedTask; }),
            Item(Ui.T("Rename Output Tab…"), () => RenameOutputTabAsync()),
            Item(Ui.T("Send to Workspace Console"), () => { SendQueryToWorkspaceConsole(); return Task.CompletedTask; }),
            Item(Ui.T("Stop Execution"), () =>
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
            Item(Ui.T("Discard Changes and Roll Back"), RevertAndRollbackAsync),
            new Separator(),
            Item(Ui.T("Previous History Statement"), () => { NavigateHistory(-1); return Task.CompletedTask; }),
            Item(Ui.T("Next History Statement"), () => { NavigateHistory(1); return Task.CompletedTask; }),
            new Separator(),
            Item(Ui.T("Compare Plans…"), () =>
            {
                ComparePlans();
                return Task.CompletedTask;
            }));

        var refactor = Group(
            Ui.T("Refactor"),
            Item(Ui.T("Rename Object…"), RenameObjectAtCaretAsync),
            Item(Ui.T("Keywords to Uppercase"), () =>
            {
                ChangeKeywordCase(upper: true);
                return Task.CompletedTask;
            }),
            Item(Ui.T("Keywords to Lowercase"), () =>
            {
                ChangeKeywordCase(upper: false);
                return Task.CompletedTask;
            }),
            Item(Ui.T("Copy Qualified Name"), () =>
            {
                _ = CopyQualifiedNameAtCaretAsync();
                return Task.CompletedTask;
            }),
            Item(Ui.T("Extract as Parameter…"), () => { ParameterizeSelection(); return Task.CompletedTask; }),
            Item(Ui.T("Restore Parameter Literal…"), () => { UnparameterizeSelection(); return Task.CompletedTask; }));

        var data = Group(
            Ui.T("Data Source"),
            Item(Ui.T("Connect to Data Source…"), ShowConnectAsync),
            Item(Ui.T("Select Data Source or Database…"), () => ShowDatabasePickerAsync()),
            Item(Ui.T("Edit Current Data Source…"), EditCurrentConnectionAsync),
            Item(Ui.T("Select Schemas to Show…"), ChooseCurrentSchemasAsync),
            Item(Ui.T("Refresh Database List"), async () =>
            {
                await RefreshDatabaseListAsync();
                SetStatus("数据库列表已刷新");
            }),
            Item(Ui.T("Reload Structure"), ReloadTreeAsync),
            new Separator(),
            Item(Ui.T("Database Diagram…"), ShowDiagramAsync),
            Item(Ui.T("Changeset…"), () => { ShowChangesetPanel(); return Task.CompletedTask; }),
            Item(Ui.T("Data Source History…"), () => { ShowDataSourceHistoryPanel(); return Task.CompletedTask; }),
            Item(Ui.T("Disconnect"), DisconnectAsync),
            new Separator(),
            Item(Ui.T("Import DDL Script…"), () => { OpenSchemaImport(); return Task.CompletedTask; }),
            Item(Ui.T("SQL Dialects…"), () => { OpenSqlDialects(); return Task.CompletedTask; }),
            Item(Ui.T("SQL Resolution Scopes…"), () => { OpenSqlResolutionScopes(); return Task.CompletedTask; }),
            Item(Ui.T("Deactivate Current Data Source"), DeactivateCurrentAsync));

        var sessionsItem = Item(Ui.T("Sessions and Locks…"), () =>
        {
            SessionsWindow.ShowAsync(this, _session, _connectionName);
            return Task.CompletedTask;
        });
        sessionsItem.IsEnabled = _session?.Descriptor.Has(Capabilities.SessionMonitor) == true;

        var tools = Group(
            Ui.T("Tools"),
            Item(Ui.T("Settings…"), () =>
            {
                ShowSettings();
                return Task.CompletedTask;
            }),
            Item(Ui.T("Server Status…"), () =>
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
            Item(Ui.T("Database Catalog…"), () =>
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
            Item(Ui.T("Custom Actions…"), () =>
            {
                DebugShowActions().Show(this);
                return Task.CompletedTask;
            }),
            Item(Ui.T("Compare Structure…"), () =>
            {
                new SchemaCompareWindow(_host, text =>
                {
                    AddQueryTab();
                    _editor.Document.Replace(0, _editor.Document.TextLength, text);
                    _editor.Focus();
                }).Show(this);
                return Task.CompletedTask;
            }),
            Item(Ui.T("Export Diagnostics Bundle…"), () =>
            {
                new DiagnosticsWindow().Show(this);
                return Task.CompletedTask;
            }),
            Item(Ui.T("Favorite Objects…"), () => { ShowFavoritesToolWindow(); return Task.CompletedTask; }),
            Item(Ui.T("Bookmark Types Management…"), () => { ShowBookmarkTypeManagerPanel(); return Task.CompletedTask; }));

        var help = Group(
            Ui.T("Help"),
            Item(Ui.T("Shortcuts…"), () =>
            {
                new InfoWindow(
                    Ui.T("Shortcuts"),
                    Ui.T("DataSurf Keymap"),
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
            Item(Ui.T("About DataSurf"), () =>
            {
                var version = typeof(ShellWindow).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";
                new InfoWindow(
                    Ui.T("About DataSurf"),
                    "DataSurf " + version,
                    Ui.T("About Tagline") + "\n\n" +
                    Ui.T("About Stack") + "\n\n" +
                    Ui.T("About Body")).ShowDialog(this);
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
        ToolTip.SetTip(button, Ui.T("Main Menu"));
        AutomationProperties.SetName(button, Ui.T("Main Menu"));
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
        var item = new MenuItem { Header = header + (isChecked() ? Ui.T("State On") : Ui.T("State Off")) };
        item.Click += (_, _) => toggle();
        return item;
    }

    /// <summary>书签列表窗的展示选项子菜单：确认删除、双向滚动与按行分组。</summary>
    private MenuItem BuildBookmarkOptionsMenu()
    {
        var root = new MenuItem { Header = Ui.T("Bookmark List Options") };
        root.Items.Add(CheckItem(Ui.T("Confirm Before Delete"),
            () => _bookmarkOptions.AskBeforeDelete,
            () => _bookmarkOptions.AskBeforeDelete = !_bookmarkOptions.AskBeforeDelete));
        root.Items.Add(CheckItem(Ui.T("Scroll to Source"),
            () => _bookmarkOptions.AutoscrollToSource,
            () => _bookmarkOptions.AutoscrollToSource = !_bookmarkOptions.AutoscrollToSource));
        root.Items.Add(CheckItem(Ui.T("Scroll from Source to Selection"),
            () => _bookmarkOptions.AutoscrollFromSource,
            () => _bookmarkOptions.AutoscrollFromSource = !_bookmarkOptions.AutoscrollFromSource));
        root.Items.Add(CheckItem(Ui.T("Group by Line"),
            () => _bookmarkOptions.GroupByLine,
            () => _bookmarkOptions.GroupByLine = !_bookmarkOptions.GroupByLine));
        return root;
    }

    /// <summary>工具窗子菜单：把既有面板 / 浮层按工具窗口径挂出独立入口。</summary>
    private MenuItem BuildToolWindowMenu()
    {
        var root = new MenuItem { Header = Ui.T("Tool Windows") };
        root.Items.Add(Item(Ui.T("Object Details"), () => { ActivateObjectDetail(); return Task.CompletedTask; }));
        root.Items.Add(Item(Ui.T("File Outline"), () => { ActivateOutlinePanel(); return Task.CompletedTask; }));
        root.Items.Add(Item(Ui.T("Execution History"), () => { ActivateHistoryPanel(); return Task.CompletedTask; }));
        root.Items.Add(Item(Ui.T("Audit"), () => { ActivateAuditPanel(); return Task.CompletedTask; }));
        root.Items.Add(Item(Ui.T("Bookmarks List"), () => { ActivateBookmarksList(); return Task.CompletedTask; }));
        root.Items.Add(Item(Ui.T("Find Bar"), () => { ActivateFindBar(); return Task.CompletedTask; }));
        root.Items.Add(Item(Ui.T("Navigation History"), () => { ActivateNavigationHistory(); return Task.CompletedTask; }));
        root.Items.Add(Item(Ui.T("Switcher Panel"), () => { ActivateSwitcher(); return Task.CompletedTask; }));
        root.Items.Add(Item(Ui.T("Command Search"), () => { ActivateSearchPalette(); return Task.CompletedTask; }));
        root.Items.Add(Item(Ui.Menu("Project View", "Alt+1"), () => { ActivateProjectToolWindow(); return Task.CompletedTask; }));
        root.Items.Add(Item(Ui.Menu("Structure Tree", "Alt+7"), () => { ActivateStructureToolWindow(); return Task.CompletedTask; }));
        root.Items.Add(Item(Ui.Menu("Data Source / Services", "Alt+8"), () => { ActivateServicesToolWindow(); return Task.CompletedTask; }));
        root.Items.Add(Item(Ui.Menu("Run / Results", "Alt+0"), () => { ActivateRunToolWindow(); return Task.CompletedTask; }));
        root.Items.Add(Item(Ui.Menu("Problems List", "Alt+6"), () => { ActivateProblemsViewToolWindow(); return Task.CompletedTask; }));
        root.Items.Add(Item(Ui.T("Hierarchy View"), () => { ActivateHierarchyToolWindow(); return Task.CompletedTask; }));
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
        var root = new MenuItem { Header = Ui.T("Numbered Bookmarks") };
        var set = new MenuItem { Header = Ui.T("Set Bookmark") };
        var go = new MenuItem { Header = Ui.T("Go to Bookmark") };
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
        root.Items.Add(Item(Ui.T("Bookmark Slots List…"), () => { ShowBookmarkSlots(); return Task.CompletedTask; }));
        root.Items.Add(Item(Ui.T("Clear Bookmark Slots"), () => { ClearBookmarkSlots(); return Task.CompletedTask; }));
        return root;
    }

    private MenuItem TabNumberItem(int number)
    {
        var item = new MenuItem { Header = Ui.T("Tab Number", number) };
        item.Click += (_, _) => GoToDocumentNumber(number);
        return item;
    }

    /// <summary>
    /// DataGrip 的眼睛按钮是“视图选项”，不是预览数据。
    /// 这里只放已经能工作的项：筛选、显示全部模式、全部折叠。
    /// </summary>
    private Button BuildViewOptionsButton()
    {
        var filter = new MenuItem { Header = Ui.T("Filter…"), Icon = Icons.View("filter", 14, Palette.Muted) };
        filter.Click += async (_, _) =>
        {
            var text = await PromptWindow.ShowAsync(
                this,
                Ui.T("Filter Objects"),
                Ui.T("Text to Contain"),
                string.Empty,
                Ui.T("Filter"),
                Ui.T("Filter Tree By Object Name"));
            if (text is null)
            {
                return;
            }

            var hits = _tree.ApplyFilter(text);
            SetStatus(text.Length == 0 ? "已清除筛选" : "筛选“" + text + "”：" + hits + " 项");
        };

        var clearFilter = new MenuItem { Header = Ui.T("Clear Filter"), Icon = Icons.View("close", 14, Palette.Muted) };
        clearFilter.Click += (_, _) =>
        {
            _tree.ApplyFilter(string.Empty);
            SetStatus("已清除筛选");
        };

        var showAll = new MenuItem { Header = Ui.T("Show All Schemas"), Icon = Icons.View("database", 14, Palette.Muted) };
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

        var collapse = new MenuItem { Header = Ui.T("Collapse All"), Icon = Icons.View("chevron-up", 14, Palette.Muted) };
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
        ToolTip.SetTip(button, Ui.T("View Options"));
        return button;
    }

    private MenuItem BuildSqlTemplateMenu()
    {
        var root = new MenuItem { Header = Ui.T("SQL Templates") };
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
        var root = new MenuItem { Header = Ui.T("Text Transformations") };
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
