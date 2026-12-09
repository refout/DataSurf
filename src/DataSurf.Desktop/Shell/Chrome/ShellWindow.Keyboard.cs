using Avalonia.Input;

namespace DataSurf.Desktop.Shell.Chrome;
/// <summary>
/// 键盘快捷键分发。
/// </summary>
internal sealed partial class ShellWindow
{
    /// <summary>物理键位到书签槽位的静态映射：Ctrl+Shift+键打书，Ctrl+键跳回，不反射装配。</summary>
    private static readonly IReadOnlyDictionary<Key, string> BookmarkSlotKeysByKey = BuildBookmarkSlotKeysByKey();

    private static IReadOnlyDictionary<Key, string> BuildBookmarkSlotKeysByKey()
    {
        var map = new Dictionary<Key, string>
        {
            [Key.D0] = "0",
            [Key.C] = "C",
            [Key.D] = "D",
            [Key.E] = "E",
            [Key.F] = "F",
            [Key.G] = "G",
            [Key.H] = "H",
            [Key.I] = "I",
            [Key.J] = "J",
            [Key.K] = "K",
            [Key.L] = "L",
            [Key.M] = "M",
            [Key.N] = "N",
            [Key.O] = "O",
            [Key.P] = "P",
            [Key.Q] = "Q",
            [Key.R] = "R",
            [Key.S] = "S",
            [Key.T] = "T",
            [Key.U] = "U",
            [Key.V] = "V",
            [Key.W] = "W",
            [Key.X] = "X",
            [Key.Y] = "Y",
            [Key.Z] = "Z",
        };
        return map;
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        // 补全浮层优先分流：无显式选中时回车 / Tab 不补全，按键放行给编辑器默认处理。
        if (RouteCompletionKeyDown(e))
        {
            return;
        }

        var ctrl = e.KeyModifiers.HasFlag(KeyModifiers.Control);
        // 设置窗沿用各平台的“首选项”习惯键位
        if (ctrl && e.Key == Key.OemComma)
        {
            e.Handled = true;
            ShowSettings();
            return;
        }

        // B8 工具窗快捷键：Alt+1 项目、Alt+7 结构、Alt+8 数据源、Alt+0 结果、Alt+6 问题。
        if (!ctrl && e.KeyModifiers == KeyModifiers.Alt)
        {
            switch (e.Key)
            {
                case Key.D1:
                    e.Handled = true;
                    ActivateProjectToolWindow();
                    return;
                case Key.D7:
                    e.Handled = true;
                    ActivateStructureToolWindow();
                    return;
                case Key.D8:
                    e.Handled = true;
                    ActivateServicesToolWindow();
                    return;
                case Key.D0:
                    e.Handled = true;
                    ActivateRunToolWindow();
                    return;
                case Key.D6:
                    e.Handled = true;
                    ActivateProblemsViewToolWindow();
                    return;
            }
        }

        if (EditorHasFocus && ctrl && e.KeyModifiers.HasFlag(KeyModifiers.Alt) && e.Key == Key.Enter)
        {
            e.Handled = true;
            InsertLineAbove();
            return;
        }

        if (EditorHasFocus && e.Key == Key.Enter && e.KeyModifiers == KeyModifiers.Shift)
        {
            e.Handled = true;
            InsertLineBelow();
            return;
        }

        if (EditorHasFocus && e.Key == Key.Enter && e.KeyModifiers == KeyModifiers.None && _settings.SmartCompletion)
        {
            if (TrySmartEnter())
            {
                e.Handled = true;
                return;
            }
        }

        if (EditorHasFocus && e.Key == Key.Tab && e.KeyModifiers == KeyModifiers.None)
        {
            if (TryHandleEditorTab())
            {
                e.Handled = true;
                return;
            }
        }

        if (EditorHasFocus && ctrl && e.KeyModifiers.HasFlag(KeyModifiers.Shift) && e.Key == Key.Delete)
        {
            e.Handled = true;
            DeleteToLineEnd();
            return;
        }

        if (e.Key == Key.Enter && e.KeyModifiers.HasFlag(KeyModifiers.Alt))
        {
            e.Handled = true;
            ApplySuggestionAtCaret();
            return;
        }

        if (ctrl && e.KeyModifiers.HasFlag(KeyModifiers.Alt) && e.Key == Key.H)
        {
            e.Handled = true;
            DismissHintAtCaret();
            return;
        }

        // IDE 缩放四档：Alt+Shift+= 增大、Alt+Shift+- 减小、Alt+Shift+0 复位；
        // Ctrl+Alt+= 实拍无效，不绑定（判定里带 Ctrl 一律不命中）。
        var ideZoom = IdeZoomBinding.Match(e.Key, e.KeyModifiers);
        if (ideZoom is not null)
        {
            e.Handled = true;
            switch (ideZoom)
            {
                case IdeZoomAction.Increase:
                    ZoomIdeIn();
                    break;
                case IdeZoomAction.Decrease:
                    ZoomIdeOut();
                    break;
                default:
                    ResetIdeZoom();
                    break;
            }

            return;
        }

        if (ctrl && e.Key == Key.OemPlus)
        {
            e.Handled = true;
            ZoomEditor(1);
            return;
        }

        if (ctrl && e.Key == Key.OemMinus)
        {
            e.Handled = true;
            ZoomEditor(-1);
            return;
        }

        if (ctrl && e.Key == Key.D0)
        {
            e.Handled = true;
            ResetEditorZoom();
            return;
        }

        if (EditorHasFocus && ctrl && DigitSlot(e.Key) is { } slot)
        {
            e.Handled = true;
            if (e.KeyModifiers.HasFlag(KeyModifiers.Shift))
            {
                SetBookmarkSlot(slot);
            }
            else
            {
                GoToBookmarkSlot(slot);
            }

            return;
        }

        if (EditorHasFocus && ctrl && BookmarkSlotKeysByKey.TryGetValue(e.Key, out var bookmarkSlot))
        {
            e.Handled = true;
            if (e.KeyModifiers.HasFlag(KeyModifiers.Shift))
            {
                ToggleBookmarkSlot(bookmarkSlot);
            }
            else
            {
                GoToBookmarkSlot(bookmarkSlot);
            }

            return;
        }

        if (EditorHasFocus && !ctrl && e.KeyModifiers == KeyModifiers.Alt && e.Key == Key.Left)
        {
            e.Handled = true;
            NavigateBack();
            return;
        }

        if (EditorHasFocus && !ctrl && e.KeyModifiers == KeyModifiers.Alt && e.Key == Key.Right)
        {
            e.Handled = true;
            NavigateForward();
            return;
        }

        if (EditorHasFocus && e.Key == Key.F11)
        {
            e.Handled = true;
            if (ctrl)
            {
                GoToAdjacentBookmark(forward: !e.KeyModifiers.HasFlag(KeyModifiers.Shift));
            }
            else
            {
                ToggleBookmark();
            }

            return;
        }

        if (ctrl && e.Key == Key.F && !e.KeyModifiers.HasFlag(KeyModifiers.Shift))
        {
            e.Handled = true;
            ShowFind(replace: false);
            return;
        }

        if (ctrl && e.Key == Key.H)
        {
            e.Handled = true;
            ShowFind(replace: true);
            return;
        }

        if (e.Key == Key.F3)
        {
            e.Handled = true;
            FindNext(forward: !e.KeyModifiers.HasFlag(KeyModifiers.Shift));
            return;
        }

        if (e.Key == Key.Escape && _findBar?.IsVisible == true)
        {
            e.Handled = true;
            CloseFindBar();
            return;
        }

        if (e.Key == Key.Escape && _quickDoc.IsVisible)
        {
            e.Handled = true;
            _quickDoc.Hide();
            return;
        }

        if (ctrl && ((e.Key == Key.K && !e.KeyModifiers.HasFlag(KeyModifiers.Shift))
            || (e.Key == Key.F && e.KeyModifiers.HasFlag(KeyModifiers.Shift))))
        {
            e.Handled = true;
            OpenSearch();
            return;
        }

        if (ctrl && e.Key == Key.Tab)
        {
            e.Handled = true;
            CycleDocument(e.KeyModifiers.HasFlag(KeyModifiers.Shift) ? -1 : 1);
            return;
        }

        if (ctrl && e.KeyModifiers.HasFlag(KeyModifiers.Shift) && e.Key == Key.T)
        {
            e.Handled = true;
            ReopenClosedDocument();
            return;
        }

        if (ctrl && e.KeyModifiers.HasFlag(KeyModifiers.Shift) && e.Key == Key.H)
        {
            e.Handled = true;
            _ = ShowFileHistoryAsync();
            return;
        }

        if (ctrl && e.Key == Key.Q)
        {
            e.Handled = true;
            _ = ShowQuickDocAsync();
            return;
        }

        if (ctrl && e.Key == Key.O)
        {
            e.Handled = true;
            _ = OpenFileAsync();
            return;
        }

        if (ctrl && e.Key == Key.S)
        {
            e.Handled = true;
            _ = SaveFileAsync(saveAs: e.KeyModifiers.HasFlag(KeyModifiers.Shift));
            return;
        }

        if (EditorHasFocus && ctrl && !e.KeyModifiers.HasFlag(KeyModifiers.Shift) && e.Key == Key.D)
        {
            e.Handled = true;
            DuplicateSelectionOrLine();
            return;
        }

        if (EditorHasFocus && ctrl && e.Key == Key.C && _editor.SelectionLength == 0)
        {
            e.Handled = true;
            _ = CopyCurrentLineAsync();
            return;
        }

        if (EditorHasFocus && ctrl && e.KeyModifiers.HasFlag(KeyModifiers.Shift) && e.Key == Key.U)
        {
            e.Handled = true;
            ToggleCase();
            return;
        }

        if (EditorHasFocus && ctrl && e.KeyModifiers.HasFlag(KeyModifiers.Shift) && e.Key == Key.J)
        {
            e.Handled = true;
            JoinLines();
            return;
        }

        if (EditorHasFocus && ctrl && e.Key == Key.OemCloseBrackets)
        {
            e.Handled = true;
            IndentSelection(outdent: false);
            return;
        }

        if (EditorHasFocus && ctrl && e.Key == Key.OemOpenBrackets)
        {
            e.Handled = true;
            IndentSelection(outdent: true);
            return;
        }

        if (EditorHasFocus && e.KeyModifiers == KeyModifiers.Alt && e.Key == Key.L)
        {
            e.Handled = true;
            SelectCurrentLine();
            return;
        }

        if (EditorHasFocus && ctrl && e.KeyModifiers.HasFlag(KeyModifiers.Shift) && e.Key == Key.M)
        {
            e.Handled = true;
            GoToMatchingBracket();
            return;
        }

        if (EditorHasFocus && ctrl && e.KeyModifiers.HasFlag(KeyModifiers.Shift) && e.Key == Key.K)
        {
            e.Handled = true;
            DeleteCurrentLine();
            return;
        }

        if (EditorHasFocus && e.KeyModifiers.HasFlag(KeyModifiers.Alt) && e.Key == Key.Up)
        {
            e.Handled = true;
            MoveCurrentLine(up: true);
            return;
        }

        if (EditorHasFocus && e.KeyModifiers.HasFlag(KeyModifiers.Alt) && e.Key == Key.Down)
        {
            e.Handled = true;
            MoveCurrentLine(up: false);
            return;
        }

        if (EditorHasFocus && ctrl && (e.Key == Key.OemQuestion || e.Key == Key.Oem2))
        {
            e.Handled = true;
            if (e.KeyModifiers.HasFlag(KeyModifiers.Shift))
            {
                ToggleBlockComment();
            }
            else
            {
                ToggleLineComment();
            }

            return;
        }

        if (EditorHasFocus && ctrl && !e.KeyModifiers.HasFlag(KeyModifiers.Alt) && e.Key == Key.L)
        {
            e.Handled = true;
            _ = GoToEditorLineAsync();
            return;
        }

        if (e.Key == Key.F5)
        {
            e.Handled = true;
            _ = ExecuteAsync();
            return;
        }

        // VS Code 风格：Ctrl+Shift+Enter 执行；其余风格仍用 F5 / Ctrl+Enter
        if (_settings.Keymap == "vscode"
            && e.Key == Key.Enter
            && e.KeyModifiers.HasFlag(KeyModifiers.Control)
            && e.KeyModifiers.HasFlag(KeyModifiers.Shift))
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
            if (e.KeyModifiers.HasFlag(KeyModifiers.Shift))
            {
                FormatSelectionOrStatement();
            }
            else
            {
                FormatSql();
            }
        }
    }
}
