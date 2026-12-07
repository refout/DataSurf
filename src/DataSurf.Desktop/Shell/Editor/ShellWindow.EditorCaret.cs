using System.Text;
using Avalonia.Input;
using Avalonia.Threading;
using AvaloniaEdit.CodeCompletion;
using DataSurf.Abstractions;
using DataSurf.Core.Editor;
using DataSurf.Editor;
using DataSurf.Sql.Structure;

namespace DataSurf.Desktop.Shell.Chrome;
/// <summary>
/// 光标位置、标识符解析、补全与诊断提示。
/// </summary>
internal sealed partial class ShellWindow
{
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

    private void ChangeKeywordCase(bool upper)
    {
        var text = _editor.Text ?? string.Empty;
        if (text.Length == 0)
        {
            return;
        }

        var selected = _editor.SelectedText ?? string.Empty;
        var start = selected.Length > 0 ? _editor.SelectionStart : 0;
        var length = selected.Length > 0 ? selected.Length : text.Length;
        var slice = selected.Length > 0 ? selected : text;

        var tokens = SqlLexer.Tokenize(slice);
        var builder = new StringBuilder(slice.Length);
        var cursor = 0;
        var keywords = SqlKeywordSet;
        foreach (var token in tokens.Where(static t => t.Kind == SqlTokenKind.Word))
        {
            builder.Append(slice, cursor, token.Start - cursor);
            var word = token.TextOf(slice);
            builder.Append(keywords.Contains(word.ToUpperInvariant())
                ? upper ? word.ToUpperInvariant() : word.ToLowerInvariant()
                : word);
            cursor = token.Start + token.Length;
        }

        builder.Append(slice, cursor, slice.Length - cursor);
        var result = builder.ToString();
        if (string.Equals(result, slice, StringComparison.Ordinal))
        {
            SetStatus("关键字大小写没有变化");
            return;
        }

        _suppressAutoComplete = true;
        _editor.Document.Replace(start, length, result);
        _editor.SelectionStart = start;
        _editor.SelectionLength = result.Length;
        _suppressAutoComplete = false;
        SetStatus(upper ? "关键字已转大写" : "关键字已转小写");
    }

    private async Task CopyQualifiedNameAtCaretAsync()
    {
        var (schema, name) = IdentifierAtCaret();
        if (name.Length == 0)
        {
            SetStatus("光标处没有可复制的对象名", error: true);
            return;
        }

        var text = string.IsNullOrEmpty(schema) ? name : schema + "." + name;
        var ok = await ClipboardText.SetAsync(this, text);
        SetStatus(ok ? "已复制 " + text : "复制失败：剪贴板不可用");
    }

    /// <summary>把光标处标识符当作对象名，查一次元数据后执行对应的 RENAME。</summary>
    private async Task RenameObjectAtCaretAsync()
    {
        if (_session is null)
        {
            SetStatus("先连接一个数据源", error: true);
            return;
        }

        var (schema, name) = IdentifierAtCaret();
        if (name.Length == 0)
        {
            SetStatus("光标处没有可重命名的对象名", error: true);
            return;
        }

        if (schema.Length == 0)
        {
            schema = _currentSchema;
        }

        try
        {
            var found = await _session.ExecuteWithParametersAsync(
                """
                select case c.relkind when 'v' then 'view' when 'm' then 'view' when 'S' then 'sequence' else 'table' end
                from pg_class c join pg_namespace n on n.oid = c.relnamespace
                where n.nspname = @p1 and c.relname = @p2 and c.relkind in ('r','p','v','m','S')
                union all
                select case t.typtype when 'd' then 'domain' else 'type' end
                from pg_type t join pg_namespace n on n.oid = t.typnamespace
                where n.nspname = @p1 and t.typname = @p2 and t.typtype in ('e','d','r')
                limit 1
                """,
                new object?[] { schema, name },
                DataSurf.Abstractions.SqlParameterStyle.Named,
                CancellationToken.None);
            if (found.Rows.Count == 0)
            {
                SetStatus("找不到对象：" + schema + "." + name, error: true);
                return;
            }

            var kind = Convert.ToString(found.Rows[0][0]) ?? "table";
            var newName = await PromptWindow.ShowAsync(
                this,
                "重命名对象",
                "新名称",
                name,
                "重命名",
                "会执行 " + kind + " " + schema + "." + name + " 的重命名语句。");
            if (string.IsNullOrWhiteSpace(newName) || newName.Equals(name, StringComparison.Ordinal))
            {
                return;
            }

            var keyword = kind switch
            {
                "view" => "view",
                "sequence" => "sequence",
                "type" => "type",
                "domain" => "domain",
                _ => "table",
            };
            await ExecuteDdlAsync(
                _session,
                "alter " + keyword + " " + Quote(schema) + "." + Quote(name)
                + " rename to " + Quote(newName.Trim()),
                "已重命名：" + name + " → " + newName.Trim());
        }
        catch (ProviderException ex)
        {
            SetStatus("重命名失败：" + ex.Message, error: true);
        }
    }

    private (string Schema, string Name) IdentifierAtCaret()
    {
        var text = _editor.Text ?? string.Empty;
        if (text.Length == 0)
        {
            return (string.Empty, string.Empty);
        }

        var offset = Math.Clamp(_editor.TextArea.Caret.Offset, 0, text.Length);
        var start = offset;
        while (start > 0 && (char.IsLetterOrDigit(text[start - 1]) || text[start - 1] is '_' or '.' or '"'))
        {
            start--;
        }

        var end = offset;
        while (end < text.Length && (char.IsLetterOrDigit(text[end]) || text[end] is '_' or '.' or '"'))
        {
            end++;
        }

        var candidate = text[start..end].Trim('"');
        if (candidate.Length == 0)
        {
            return (string.Empty, string.Empty);
        }

        var parts = candidate.Split('.', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length >= 2
            ? (parts[^2].Trim('"'), parts[^1].Trim('"'))
            : (string.Empty, parts[^1].Trim('"'));
    }

    private bool EditorHasFocus => _editor.IsFocused || _editor.TextArea.IsFocused;

    /// <summary>跑结构检查。silent 表示由打字触发，没发现问题时不覆盖状态栏。</summary>
    private void RunDiagnostics(bool silent)
    {
        var text = _editor.Text ?? string.Empty;
        var all = SqlDiagnostics.Run(text, _schema.Tables);

        // 结构没就绪时表/列比对不出来，但括号、引号闭合是连接无关的，仍然标出来
        if (_schema.TableCount == 0)
        {
            var pairDiagnostics = all.Where(IsPairDiagnostic).ToArray();
            _overlay.SetDiagnostics(pairDiagnostics);
            if (_session is not null)
            {
                SetStatus("结构加载中，检查暂缓");
            }

            return;
        }

        var diagnostics = all
            .Where(diagnostic => diagnostic.Severity == SqlDiagnosticSeverity.Warning
                ? _settings.CheckWarnings
                : _settings.CheckErrors)
            .Where(diagnostic => !IsDismissed(diagnostic))
            .ToArray();
        // 具体原因标在出错位置上（错误锯齿、警告虚线、悬停说明），状态栏只报数量
        _overlay.SetDiagnostics(diagnostics);

        if (diagnostics.Length == 0)
        {
            if (!silent)
            {
                SetStatus("没发现问题");
            }

            return;
        }

        var errors = diagnostics.Count(static d => d.Severity == SqlDiagnosticSeverity.Error);
        var warnings = diagnostics.Length - errors;
        var summary = errors > 0 ? errors + " 处错误" : string.Empty;
        if (warnings > 0)
        {
            summary = summary.Length == 0 ? warnings + " 条提示" : summary + " · " + warnings + " 条提示";
        }

        SetStatus(summary, error: errors > 0);
    }

    private static bool IsPairDiagnostic(SqlDiagnostic diagnostic) => diagnostic.Word is
        "(" or "[" or "{" or ")" or "]" or "}" or "'" or "\"" or "$$";

    /// <summary>提示的稳定标识：同一个词、同一等级就算同一条，重算后仍能认出是它。</summary>
    private static string HintKey(SqlDiagnostic diagnostic) => (int)diagnostic.Severity + "|" + diagnostic.Word;

    private bool IsDismissed(SqlDiagnostic diagnostic) =>
        _activeQuery is { } query && query.DismissedHints.Contains(HintKey(diagnostic));

    /// <summary>Ctrl+Alt+H：关掉光标处的提示，只记在当前文档上。</summary>
    private void DismissHintAtCaret()
    {
        var diagnostic = _overlay.At(_editor.CaretOffset);
        if (diagnostic is null || _activeQuery is not { } query)
        {
            SetStatus("这里没有可关闭的提示");
            return;
        }

        query.DismissedHints.Add(HintKey(diagnostic));
        RunDiagnostics(silent: true);
        SetStatus("已关闭这条提示");
    }

    /// <summary>Alt+Enter：光标处的诊断带有修正建议时直接替换，没有就如实说没有。</summary>
    private void ApplySuggestionAtCaret()
    {
        var diagnostic = _overlay.At(_editor.CaretOffset);
        if (diagnostic?.Suggestion is not { } suggestion)
        {
            SetStatus("这里没有可用的修正建议");
            return;
        }

        var length = Math.Max(diagnostic.Length, 1);
        _editor.Document.Replace(diagnostic.Start, length, suggestion);
        _editor.CaretOffset = diagnostic.Start + suggestion.Length;
        RunDiagnostics(silent: true);
        SetStatus("已改为 " + suggestion);
    }

    private void OnTextEntered(object? sender, TextInputEventArgs e)
    {
        if (_suppressAutoComplete)
        {
            return;
        }

        var text = e.Text;
        if (string.IsNullOrEmpty(text) || text.Length != 1)
        {
            return;
        }

        var ch = text[0];
        if (TrySmartPairInsert(ch))
        {
            e.Handled = true;
            return;
        }

        var isWord = char.IsLetter(ch) || ch == '_';
        if (!isWord && ch != '.')
        {
            return;
        }

        if (!_settings.SmartCompletion)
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

    /// <summary>括号/引号自动补全：启用时成对插入；光标后已是对应闭合符则直接跳过。</summary>
    private bool TrySmartPairInsert(char ch)
    {
        var closing = ch switch
        {
            '(' => ")",
            '[' => "]",
            '{' => "}",
            _ => string.Empty,
        };
        var isQuote = ch is '"' or '\'';
        if (closing.Length == 0 && !isQuote)
        {
            return false;
        }

        if (closing.Length > 0 && !_settings.SmartBrackets)
        {
            return false;
        }

        if (isQuote && !_settings.SmartQuotes)
        {
            return false;
        }

        var caret = _editor.TextArea.Caret.Offset;
        var document = _editor.Text ?? string.Empty;

        // 闭合符已在光标后：跳过它，避免重复输入。
        if (caret < document.Length && document[caret] == ch)
        {
            _editor.TextArea.Caret.Offset = caret + 1;
            return true;
        }

        var pair = closing.Length > 0 ? $"{ch}{closing}" : $"{ch}{ch}";
        _suppressAutoComplete = true;
        _editor.Document.Insert(caret, pair);
        _editor.TextArea.Caret.Offset = caret + 1;
        _suppressAutoComplete = false;
        return true;
    }

    /// <summary>回车续缩进/续注释：沿用上行缩进，SQL <c>--</c> 与块注释续行加前缀。</summary>
    private bool TrySmartEnter()
    {
        var document = _editor.Document;
        var caret = _editor.TextArea.Caret.Offset;
        var line = document.GetLineByOffset(caret);
        var lineText = document.GetText(line.Offset, line.Length);
        var leading = new string(lineText.TakeWhile(static c => char.IsWhiteSpace(c)).ToArray());
        var trimmed = lineText.TrimStart();

        var continuation = leading;
        if (trimmed.StartsWith("--", StringComparison.Ordinal))
        {
            continuation += "-- ";
        }
        else if (trimmed.StartsWith("/*", StringComparison.Ordinal))
        {
            continuation += " * ";
        }

        var insert = "\n" + continuation;
        _suppressAutoComplete = true;
        document.Insert(caret, insert);
        _editor.TextArea.Caret.Offset = caret + insert.Length;
        _suppressAutoComplete = false;
        return true;
    }

    private async Task CompleteAsync(bool quiet = false)
    {
        var text = _editor.Text ?? string.Empty;
        var caret = _editor.TextArea.Caret.Offset;
        var provider = new SqlCompletionProvider(
            _schema.Tables,
            _session?.Descriptor.Id,
            BuildTypedColumns(),
            connected: _session is not null);
        var items = await provider
            .GetAsync(new CompletionRequest(text, caret, null, null), CancellationToken.None);

        if (items.Count == 0)
        {
            if (!quiet)
            {
                SetStatus("没有匹配的候选");
            }

            return;
        }

        if (!provider.HasSchema && !quiet)
        {
            SetStatus("未连接：仅关键字与函数补全");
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

        // AvaloniaEdit 程序化 Show 不会自动预选首项（headless 实测 SelectedItem=null、SelectedIndex=-1），
        // 这里显式高亮第一项并滚到顶部。
        if (window.CompletionList.CompletionData.Count > 0)
        {
            window.CompletionList.SelectedItem = window.CompletionList.CompletionData[0];
        }
    }

    /// <summary>
    /// 补全浮层打开期间的按键分流：回车 / Tab / Esc 走 <see cref="CompletionAcceptPolicy"/>。
    /// 返回 true 表示按键已被浮层处置，不再走后续快捷键与默认输入。
    /// </summary>
    private bool RouteCompletionKeyDown(KeyEventArgs e)
    {
        var window = _completion;
        var isOpen = window is { IsVisible: true };
        var hasSelection = window?.CompletionList.SelectedItem is not null;
        var candidateCount = window?.CompletionList.CompletionData.Count ?? 0;

        var kind = e.Key switch
        {
            Key.Return => CompletionKeyKind.Enter,
            Key.Tab => CompletionKeyKind.Tab,
            Key.Escape => CompletionKeyKind.Escape,
            _ => CompletionKeyKind.Other,
        };

        var outcome = CompletionAcceptPolicy.Decide(isOpen, hasSelection, candidateCount, kind);
        switch (outcome)
        {
            case CompletionOutcome.Accept:
                // 接受走 AvaloniaEdit 插入通道：关窗后由 Complete 替换前缀并落光标，不连带执行语句。
                window!.CompletionList.RequestInsertion(e);
                e.Handled = true;
                return true;
            case CompletionOutcome.CloseOnly:
                window!.Hide();
                e.Handled = true;
                return true;
            default:
                // 浮层打开但无选中项时，先关窗剥离堆叠输入处理器，避免库默认逻辑吞掉回车 / Tab；
                // 方向键等其他按键不在此关窗。
                if (isOpen && kind is CompletionKeyKind.Enter or CompletionKeyKind.Tab)
                {
                    window!.Hide();
                }

                return false;
        }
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

    /// <summary>把快照里对齐的列名与类型名拼成补全侧模型；快照未带类型时返回空，补全只显示列名。</summary>
    private Dictionary<string, IReadOnlyList<EditorColumn>>? BuildTypedColumns()
    {
        if (_schema.ColumnTypes.Count == 0)
        {
            return null;
        }

        var result = new Dictionary<string, IReadOnlyList<EditorColumn>>(StringComparer.OrdinalIgnoreCase);
        foreach (var (table, columns) in _schema.Tables)
        {
            var types = _schema.ColumnTypes.TryGetValue(table, out var aligned)
                ? aligned
                : Array.Empty<string>();
            result[table] = columns
                .Select((name, index) => new EditorColumn(name, index < types.Count ? types[index] : null))
                .ToArray();
        }

        return result;
    }

    /// <summary>把文本插到光标处；没有页签就先开一个。</summary>
    private void InsertTextAtCaret(string text)
    {
        if (_docOrder.Count == 0)
        {
            AddQueryTab();
        }

        var length = (_editor.Text ?? string.Empty).Length;
        var caret = Math.Clamp(_editor.CaretOffset, 0, length);
        _editor.Document.Insert(caret, text);
        _editor.CaretOffset = caret + text.Length;
        _editor.Focus();
    }

    /// <summary>Create/Modify 对话框的“在查询控制台中打开”：开新页并整段放入预览 SQL。</summary>
    private void OpenSqlInConsole(string sql)
    {
        AddQueryTab();
        _editor.Document.Replace(0, _editor.Document.TextLength, sql);
        _editor.CaretOffset = 0;
        _editor.Focus();
    }

    /// <summary>光标所在的标识符，含 schema 点号。</summary>
    private string CaretWord()
    {
        var text = _editor.Text ?? string.Empty;
        var offset = Math.Clamp(_editor.TextArea.Caret.Offset, 0, text.Length);
        var start = offset;
        while (start > 0 && IsWordChar(text[start - 1]))
        {
            start--;
        }

        var end = offset;
        while (end < text.Length && IsWordChar(text[end]))
        {
            end++;
        }

        return text[start..end];
    }

    private static bool IsWordChar(char c) => char.IsLetterOrDigit(c) || c is '_' or '$' or '.';

    private async Task CopyQualifiedNameAsync(string text)
    {
        var copied = await ClipboardText.SetAsync(this, text);
        SetStatus(copied ? "已复制 " + text : "复制失败", error: !copied);
    }

    private void GoToAdjacentBlankLine(bool forward)
    {
        var document = _editor.Document;
        if (document.LineCount == 0)
        {
            return;
        }

        var line = _editor.TextArea.Caret.Line;
        for (var step = 1; step <= document.LineCount; step++)
        {
            var number = forward
                ? (line + step - 1) % document.LineCount + 1
                : (line - step - 1 + document.LineCount * 2) % document.LineCount + 1;
            if (_editor.Document.GetText(_editor.Document.GetLineByNumber(number)).Trim().Length == 0)
            {
                _editor.TextArea.Caret.Line = number;
                _editor.TextArea.Caret.Column = 1;
                _editor.TextArea.Caret.BringCaretToView();
                _editor.Focus();
                SetStatus("空行：第 " + number + " 行");
                return;
            }
        }

        SetStatus("没有空行");
    }

    private void GoToAdjacentStatement(bool forward)
    {
        var text = _editor.Text ?? string.Empty;
        var range = CurrentStatementRange();
        if (forward)
        {
            var from = range?.End ?? _editor.TextArea.Caret.Offset;
            var semi = text.IndexOf(';', Math.Clamp(from, 0, text.Length));
            if (semi < 0)
            {
                SetStatus("已经是最后一条语句");
                return;
            }

            var start = semi + 1;
            while (start < text.Length && char.IsWhiteSpace(text[start]))
            {
                start++;
            }

            MoveCaretTo(start);
            SetStatus("下一条语句");
        }
        else
        {
            var from = range?.Start ?? _editor.TextArea.Caret.Offset;
            var semi = text.LastIndexOf(';', Math.Max(0, from - 1));
            if (semi < 0)
            {
                SetStatus("已经是第一条语句");
                return;
            }

            var previous = text.LastIndexOf(';', Math.Max(0, semi - 1));
            var start = previous + 1;
            while (start < text.Length && char.IsWhiteSpace(text[start]))
            {
                start++;
            }

            MoveCaretTo(start);
            SetStatus("上一条语句");
        }
    }

    private void GoToDocumentEdge(bool last)
    {
        var document = _editor.Document;
        var line = last ? document.LineCount : 1;
        _editor.TextArea.Caret.Line = line;
        _editor.TextArea.Caret.Column = last
            ? Math.Max(1, document.GetLineByNumber(line).Length + 1)
            : 1;
        _editor.TextArea.Caret.BringCaretToView();
        _editor.Focus();
    }

    private (int Start, int Length) CurrentWordRange()
    {
        var text = _editor.Text ?? string.Empty;
        var caret = Math.Clamp(_editor.TextArea.Caret.Offset, 0, text.Length);
        var start = caret;
        var end = caret;
        while (start > 0 && IsWordChar(text[start - 1]))
        {
            start--;
        }

        while (end < text.Length && IsWordChar(text[end]))
        {
            end++;
        }

        return (start, Math.Max(1, end - start));
    }

    private void SelectCurrentWord()
    {
        var (start, length) = CurrentWordRange();
        _editor.Select(start, length);
        _editor.Focus();
    }

    private void ExpandSelection()
    {
        var selection = _editor.TextArea.Selection;
        var current = selection.IsEmpty
            ? (Start: -1, Length: 0)
            : (Start: selection.SurroundingSegment.Offset, Length: selection.SurroundingSegment.Length);
        if (_selectionPath.Count == 0
            || current.Start != _selectionPath[^1].Start
            || current.Length != _selectionPath[^1].Length)
        {
            _selectionPath.Clear();
            if (!selection.IsEmpty)
            {
                _selectionPath.Add(current);
            }
        }

        var baseRange = _selectionPath.Count > 0 ? _selectionPath[^1] : CurrentWordRange();
        var next = NextSelectionRange(baseRange);
        if (next.Length <= baseRange.Length && next.Length < _editor.Document.TextLength)
        {
            next = (0, _editor.Document.TextLength);
        }

        if (next == baseRange && _selectionPath.Count > 0)
        {
            SetStatus("已经选到整篇");
            return;
        }

        _selectionPath.Add(next);
        _editor.Select(next.Start, next.Length);
        _editor.TextArea.Caret.Offset = next.Start + next.Length;
        SetStatus("已扩大选区");
    }

    private (int Start, int Length) NextSelectionRange((int Start, int Length) range)
    {
        var document = _editor.Document;
        var line = document.GetLineByOffset(Math.Clamp(range.Start, 0, document.TextLength));
        var lineRange = (Start: line.Offset, Length: line.Length);
        var statement = CurrentStatementRange();
        if (statement is { } found)
        {
            if (range.Start == found.Start && range.Length == found.Length)
            {
                return (0, document.TextLength);
            }

            if (range.Start == lineRange.Start && range.Length >= lineRange.Length)
            {
                return (found.Start, found.Length);
            }
        }

        if (range.Start >= lineRange.Start && range.Start + range.Length <= line.Offset + line.Length)
        {
            return lineRange;
        }

        return (0, document.TextLength);
    }

    private void ShrinkSelection()
    {
        if (_selectionPath.Count == 0)
        {
            SetStatus("没有可缩小的选区");
            return;
        }

        _selectionPath.RemoveAt(_selectionPath.Count - 1);
        if (_selectionPath.Count == 0)
        {
            _editor.Select(_editor.TextArea.Caret.Offset, 0);
        }
        else
        {
            var range = _selectionPath[^1];
            _editor.Select(range.Start, range.Length);
            _editor.TextArea.Caret.Offset = range.Start + range.Length;
        }

        _editor.Focus();
    }

    private void GoToAdjacentOccurrence(bool forward)
    {
        var selection = _editor.TextArea.Selection;
        var needle = selection.IsEmpty ? CurrentWordText() : selection.GetText();
        if (string.IsNullOrEmpty(needle))
        {
            SetStatus("先选中要查找的文本");
            return;
        }

        var text = _editor.Text ?? string.Empty;
        var anchor = selection.IsEmpty
            ? _editor.TextArea.Caret.Offset
            : (forward ? selection.SurroundingSegment.Offset + selection.SurroundingSegment.Length : selection.SurroundingSegment.Offset);
        var index = forward
            ? text.IndexOf(needle, Math.Clamp(anchor, 0, text.Length), StringComparison.Ordinal)
            : text.LastIndexOf(needle, Math.Clamp(anchor - 1, 0, Math.Max(0, text.Length - 1)), StringComparison.Ordinal);
        if (index < 0)
        {
            index = forward
                ? text.IndexOf(needle, 0, StringComparison.Ordinal)
                : text.LastIndexOf(needle, Math.Max(0, text.Length - 1), StringComparison.Ordinal);
        }

        if (index < 0)
        {
            SetStatus("没有其他匹配");
            return;
        }

        _editor.Select(index, needle.Length);
        _editor.TextArea.Caret.Offset = index + needle.Length;
        _editor.TextArea.Caret.BringCaretToView();
        _editor.Focus();
    }

    private string CurrentWordText()
    {
        var (start, length) = CurrentWordRange();
        var text = _editor.Text ?? string.Empty;
        return start >= 0 && start + length <= text.Length ? text.Substring(start, length) : string.Empty;
    }

    private void MoveCaretTo(int offset)
    {
        _editor.TextArea.Caret.Offset = Math.Clamp(offset, 0, _editor.Document.TextLength);
        _editor.TextArea.Caret.BringCaretToView();
        _editor.Focus();
    }

    internal void DebugKeywordCase(bool upper) => ChangeKeywordCase(upper);

    internal Task DebugExplainAnalyzeAsync() => ExplainAnalyzeAsync();

    internal Task DebugCopyQualifiedNameAsync() => CopyQualifiedNameAtCaretAsync();

    /// <summary>当前要执行的语句：有选区取选区，否则取光标所在的一条。</summary>
    private string CurrentStatement()
    {
        var selection = _editor.TextArea.Selection;
        if (!selection.IsEmpty)
        {
            return selection.GetText();
        }

        return StatementAtCaret(_editor.Text ?? string.Empty, _editor.TextArea.Caret.Offset);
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

    /// <summary>自检用：把第一条带建议的诊断就地改掉，返回改完的 SQL。</summary>
    internal string ApplyFirstSuggestionForTest()
    {
        var text = _editor.Text ?? string.Empty;
        var first = SqlDiagnostics.Run(text, _schema.Tables)
            .FirstOrDefault(static diagnostic => diagnostic.Suggestion is not null);
        if (first is null)
        {
            return text;
        }

        _editor.CaretOffset = first.Start + 1;
        ApplySuggestionAtCaret();
        return _editor.Text ?? string.Empty;
    }

    /// <summary>自检用：关掉第一条提示，返回还剩几条。</summary>
    internal string DismissFirstHintForTest()
    {
        var first = SqlDiagnostics.Run(_editor.Text ?? string.Empty, _schema.Tables)
            .FirstOrDefault(diagnostic => !IsDismissed(diagnostic));
        if (first is null)
        {
            return "none";
        }

        _editor.CaretOffset = first.Start + 1;
        DismissHintAtCaret();
        return SqlDiagnostics.Run(_editor.Text ?? string.Empty, _schema.Tables)
            .Count(diagnostic => !IsDismissed(diagnostic))
            .ToString();
    }

    /// <summary>自检用：跑一遍停顿诊断并返回当前问题数。</summary>
    internal void RunDiagnosticsForTest() => RunDiagnostics(silent: true);

    internal int CurrentDiagnosticCountForTest => _overlay.CurrentDiagnostics.Count;

    /// <summary>自检用：光标移到文本末尾。</summary>
    internal void MoveCaretToEndForTest() =>
        _editor.TextArea.Caret.Offset = (_editor.Text ?? string.Empty).Length;

    /// <summary>自检用：把光标放到指定偏移。</summary>
    internal void SetCaretOffsetForTest(int offset) => _editor.TextArea.Caret.Offset = offset;

    /// <summary>自检用：打开当前光标处的补全浮层。</summary>
    internal Task OpenCompletionForTestAsync() => CompleteAsync(quiet: false);

    /// <summary>自检用：取当前已打开的补全浮层（顶层窗口，主窗位图不包含它）。</summary>
    internal CompletionWindow? CompletionWindowForTest => _completion;

    /// <summary>自检用：关闭补全浮层。</summary>
    internal void CloseCompletionForTest() => _completion?.Close();

    /// <summary>给无人值守自检用：数一下当前光标处能补出多少候选。</summary>
    internal async Task<int> CountCompletionsAsync()
    {
        var text = _editor.Text ?? string.Empty;
        var items = await new SqlCompletionProvider(
                _schema.Tables,
                _session?.Descriptor.Id,
                BuildTypedColumns(),
                connected: _session is not null)
            .GetAsync(new CompletionRequest(text, _editor.TextArea.Caret.Offset, null, null), CancellationToken.None);
        return items.Count;
    }
}
