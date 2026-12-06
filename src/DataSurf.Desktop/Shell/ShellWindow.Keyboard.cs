using Avalonia.Input;

namespace DataSurf.Desktop.Shell;
/// <summary>
/// 键盘快捷键分发。
/// </summary>
internal sealed partial class ShellWindow
{
    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        var ctrl = e.KeyModifiers.HasFlag(KeyModifiers.Control);
        // 设置窗沿用各平台的“首选项”习惯键位
        if (ctrl && e.Key == Key.OemComma)
        {
            e.Handled = true;
            ShowSettings();
            return;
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
