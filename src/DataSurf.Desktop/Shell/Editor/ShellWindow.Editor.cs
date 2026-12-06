using System.Text;
using System.Text.RegularExpressions;
using DataSurf.Core;
using DataSurf.Sql.Structure;

namespace DataSurf.Desktop.Shell.Chrome;
/// <summary>
/// 编辑器行与选区变换、注释、括号与语句级导航。
/// </summary>
internal sealed partial class ShellWindow
{
    private void DuplicateCurrentLine()
    {
        var document = _editor.Document;
        var line = document.GetLineByNumber(_editor.TextArea.Caret.Line);
        var text = document.GetText(line.Offset, line.Length);
        var insertAt = line.EndOffset;
        document.Insert(insertAt, Environment.NewLine + text);
        _editor.TextArea.Caret.Offset = insertAt + Environment.NewLine.Length + text.Length;
    }

    private void DeleteCurrentLine()
    {
        var document = _editor.Document;
        var line = document.GetLineByNumber(_editor.TextArea.Caret.Line);
        var caret = line.Offset;
        if (document.LineCount == 1)
        {
            document.Remove(0, document.TextLength);
            caret = 0;
        }
        else if (line.LineNumber < document.LineCount)
        {
            document.Remove(line.Offset, line.TotalLength);
        }
        else
        {
            var previous = document.GetLineByNumber(line.LineNumber - 1);
            document.Remove(previous.EndOffset, document.TextLength - previous.EndOffset);
            caret = previous.Offset;
        }

        _editor.TextArea.Caret.Offset = Math.Clamp(caret, 0, document.TextLength);
    }

    private void MoveCurrentLine(bool up)
    {
        var document = _editor.Document;
        var line = document.GetLineByNumber(_editor.TextArea.Caret.Line);
        var column = Math.Max(0, _editor.TextArea.Caret.Offset - line.Offset);
        if (up && line.LineNumber <= 1)
        {
            return;
        }

        if (!up && line.LineNumber >= document.LineCount)
        {
            return;
        }

        var text = document.GetText(line.Offset, line.Length);
        var other = document.GetLineByNumber(line.LineNumber + (up ? -1 : 1));
        var otherText = document.GetText(other.Offset, other.Length);
        var start = up ? other.Offset : line.Offset;
        var end = up ? line.EndOffset : other.EndOffset;
        var replacement = up
            ? text + Environment.NewLine + otherText
            : otherText + Environment.NewLine + text;
        document.Replace(start, end - start, replacement);
        var caret = up
            ? start + Math.Min(column, text.Length)
            : start + otherText.Length + Environment.NewLine.Length + Math.Min(column, text.Length);
        _editor.TextArea.Caret.Offset = Math.Clamp(caret, 0, document.TextLength);
    }

    private void ToggleLineComment()
    {
        var document = _editor.Document;
        var selectionStart = _editor.SelectionStart;
        var selectionLength = _editor.SelectionLength;
        var startLine = document.GetLineByOffset(Math.Clamp(selectionStart, 0, document.TextLength)).LineNumber;
        var endOffset = selectionLength == 0
            ? _editor.TextArea.Caret.Offset
            : Math.Clamp(selectionStart + selectionLength - 1, 0, document.TextLength);
        var endLine = document.GetLineByOffset(endOffset).LineNumber;

        var lines = new List<AvaloniaEdit.Document.DocumentLine>();
        var allCommented = true;
        for (var number = startLine; number <= endLine; number++)
        {
            var line = document.GetLineByNumber(number);
            lines.Add(line);
            var text = document.GetText(line.Offset, line.Length);
            if (text.Length > 0 && !text.StartsWith("--", StringComparison.Ordinal))
            {
                allCommented = false;
            }
        }

        for (var index = lines.Count - 1; index >= 0; index--)
        {
            var line = lines[index];
            var text = document.GetText(line.Offset, line.Length);
            if (allCommented)
            {
                if (text.StartsWith("-- ", StringComparison.Ordinal))
                {
                    document.Remove(line.Offset, 3);
                }
                else if (text.StartsWith("--", StringComparison.Ordinal))
                {
                    document.Remove(line.Offset, 2);
                }
            }
            else if (text.Length > 0)
            {
                document.Insert(line.Offset, "-- ");
            }
        }

        _editor.TextArea.Caret.Offset = Math.Clamp(selectionStart, 0, document.TextLength);
    }

    private void InsertTimestamp()
    {
        var text = "-- " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + Environment.NewLine;
        _editor.Document.Insert(_editor.TextArea.Caret.Offset, text);
    }

    /// <summary>有选区复制选区，没有选区复制光标所在整行。</summary>
    private async Task CopyCurrentLineAsync()
    {
        var text = _editor.SelectionLength > 0
            ? _editor.SelectedText ?? string.Empty
            : _editor.Document.GetText(
                _editor.Document.GetLineByNumber(_editor.TextArea.Caret.Line).Offset,
                _editor.Document.GetLineByNumber(_editor.TextArea.Caret.Line).Length);
        var copied = await ClipboardText.SetAsync(this, text);
        SetStatus(copied ? "已复制 " + text.Length + " 个字符" : "复制失败：剪贴板不可用", error: !copied);
    }

    /// <summary>有选区复制选区，否则复制整行，和 IntelliJ 的 Ctrl+D 一致。</summary>
    private void DuplicateSelectionOrLine()
    {
        if (_editor.SelectionLength > 0)
        {
            var start = _editor.SelectionStart;
            var text = _editor.SelectedText ?? string.Empty;
            _editor.Document.Insert(start + text.Length, text);
            _editor.Select(start + text.Length, text.Length);
            return;
        }

        DuplicateCurrentLine();
    }

    private void ToggleBlockComment()
    {
        var document = _editor.Document;
        var hasSelection = _editor.SelectionLength > 0;
        var start = hasSelection
            ? _editor.SelectionStart
            : document.GetLineByNumber(_editor.TextArea.Caret.Line).Offset;
        var length = hasSelection
            ? _editor.SelectionLength
            : document.GetLineByNumber(_editor.TextArea.Caret.Line).Length;
        var text = document.GetText(start, length);
        if (text.Length == 0)
        {
            SetStatus("当前行没有内容可注释");
            return;
        }

        string replacement;
        if (text.StartsWith("/*", StringComparison.Ordinal) && text.EndsWith("*/", StringComparison.Ordinal))
        {
            replacement = text.Length > 4 ? text[2..^2].Trim() : string.Empty;
        }
        else
        {
            replacement = "/* " + text + " */";
        }

        document.Replace(start, length, replacement);
        _editor.Select(start, replacement.Length);
    }

    /// <summary>只格式化选区或光标所在语句，保留文件其余部分。</summary>
    private void FormatSelectionOrStatement()
    {
        var document = _editor.Document;
        var full = _editor.Text ?? string.Empty;
        var start = 0;
        var length = 0;
        if (_editor.SelectionLength > 0)
        {
            start = _editor.SelectionStart;
            length = _editor.SelectionLength;
        }
        else if (CurrentStatementRange() is { } statement)
        {
            start = statement.Start;
            length = statement.Length;
        }
        else
        {
            SetStatus("光标不在可格式化的语句上");
            return;
        }

        if (length <= 0)
        {
            return;
        }

        var original = document.GetText(start, length);
        var formatted = SqlFormatter.Format(original).TrimEnd();
        if (string.Equals(original, formatted, StringComparison.Ordinal))
        {
            SetStatus("这段已经排好");
            return;
        }

        document.Replace(start, length, formatted);
        _editor.Select(start, formatted.Length);
        SetStatus("已格式化选区");
    }

    private void ToggleCase()
    {
        var document = _editor.Document;
        var text = _editor.Text ?? string.Empty;
        var start = _editor.SelectionStart;
        var length = _editor.SelectionLength;
        if (length == 0)
        {
            var caret = Math.Clamp(_editor.TextArea.Caret.Offset, 0, text.Length);
            start = caret;
            while (start > 0 && IsWordChar(text[start - 1]))
            {
                start--;
            }

            var end = caret;
            while (end < text.Length && IsWordChar(text[end]))
            {
                end++;
            }

            length = end - start;
        }

        if (length == 0)
        {
            return;
        }

        var original = document.GetText(start, length);
        var upper = original.Any(char.IsLower);
        var replacement = upper ? original.ToUpperInvariant() : original.ToLowerInvariant();
        if (string.Equals(original, replacement, StringComparison.Ordinal))
        {
            return;
        }

        document.Replace(start, length, replacement);
        _editor.Select(start, replacement.Length);
    }

    /// <summary>把选中行或当前行与下一行并成一行，行首尾空白收掉。</summary>
    private void JoinLines()
    {
        var document = _editor.Document;
        var selectionStart = _editor.SelectionStart;
        var first = document.GetLineByOffset(Math.Clamp(selectionStart, 0, document.TextLength));
        var endOffset = _editor.SelectionLength > 0
            ? Math.Clamp(selectionStart + _editor.SelectionLength - 1, 0, document.TextLength)
            : first.EndOffset;
        var last = document.GetLineByOffset(endOffset);
        if (last.LineNumber == first.LineNumber)
        {
            if (first.LineNumber >= document.LineCount)
            {
                SetStatus("最后一行没有可合并的下一行");
                return;
            }

            last = document.GetLineByNumber(first.LineNumber + 1);
        }

        var lines = new List<string>();
        for (var number = first.LineNumber; number <= last.LineNumber; number++)
        {
            var line = document.GetLineByNumber(number);
            lines.Add(document.GetText(line.Offset, line.Length).Trim());
        }

        var joined = string.Join(" ", lines).Trim();
        document.Replace(first.Offset, last.EndOffset - first.Offset, joined);
        _editor.TextArea.Caret.Offset = first.Offset + joined.Length;
    }

    private void SplitLine()
    {
        var offset = _editor.TextArea.Caret.Offset;
        _editor.Document.Insert(offset, Environment.NewLine);
        _editor.TextArea.Caret.Offset = offset + Environment.NewLine.Length;
    }

    private void SortSelectedLines(bool descending = false)
    {
        var document = _editor.Document;
        if (_editor.SelectionLength == 0)
        {
            SetStatus("先选中要排序的多行");
            return;
        }

        var start = _editor.SelectionStart;
        var end = Math.Clamp(start + _editor.SelectionLength - 1, 0, document.TextLength);
        var first = document.GetLineByOffset(start);
        var last = document.GetLineByOffset(end);
        if (last.LineNumber <= first.LineNumber)
        {
            SetStatus("至少选中两行才能排序");
            return;
        }

        var lines = SelectedLineTexts(first, last);
        lines.Sort(StringComparer.OrdinalIgnoreCase);
        if (descending)
        {
            lines.Reverse();
        }

        var replacement = string.Join(Environment.NewLine, lines);
        document.Replace(first.Offset, last.EndOffset - first.Offset, replacement);
        _editor.Select(first.Offset, replacement.Length);
    }

    private List<string> SelectedLineTexts(AvaloniaEdit.Document.DocumentLine first, AvaloniaEdit.Document.DocumentLine last)
    {
        var document = _editor.Document;
        var lines = new List<string>();
        for (var number = first.LineNumber; number <= last.LineNumber; number++)
        {
            var line = document.GetLineByNumber(number);
            lines.Add(document.GetText(line.Offset, line.Length));
        }

        return lines;
    }

    private bool TryGetSelectedLineRange(out AvaloniaEdit.Document.DocumentLine first, out AvaloniaEdit.Document.DocumentLine last)
    {
        var document = _editor.Document;
        first = document.GetLineByOffset(Math.Clamp(_editor.SelectionStart, 0, document.TextLength));
        last = first;
        if (_editor.SelectionLength == 0)
        {
            return false;
        }

        var end = Math.Clamp(_editor.SelectionStart + _editor.SelectionLength - 1, 0, document.TextLength);
        last = document.GetLineByOffset(end);
        return true;
    }

    /// <summary>选中行去重，保留第一次出现的行。</summary>
    private void RemoveDuplicateLines()
    {
        if (!TryGetSelectedLineRange(out var first, out var last))
        {
            SetStatus("至少选中两行才能去重");
            return;
        }

        var lines = SelectedLineTexts(first, last);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var kept = lines.Where(seen.Add).ToList();
        var replacement = string.Join(Environment.NewLine, kept);
        _editor.Document.Replace(first.Offset, last.EndOffset - first.Offset, replacement);
        _editor.Select(first.Offset, replacement.Length);
        SetStatus("已移除 " + (lines.Count - kept.Count) + " 行重复内容");
    }

    /// <summary>只删除相邻重复行，间隔出现的相同行保留。</summary>
    private void RemoveConsecutiveDuplicateLines()
    {
        if (!TryGetSelectedLineRange(out var first, out var last))
        {
            SetStatus("至少选中两行才能去重");
            return;
        }

        var lines = SelectedLineTexts(first, last);
        var kept = new List<string>(lines.Count);
        string? previous = null;
        foreach (var line in lines)
        {
            if (!string.Equals(line, previous, StringComparison.Ordinal))
            {
                kept.Add(line);
                previous = line;
            }
        }

        var replacement = string.Join(Environment.NewLine, kept);
        _editor.Document.Replace(first.Offset, last.EndOffset - first.Offset, replacement);
        _editor.Select(first.Offset, replacement.Length);
        SetStatus("已移除 " + (lines.Count - kept.Count) + " 行连续重复");
    }

    /// <summary>给选中每一行末尾追加后缀，已有该后缀的行跳过。</summary>
    private void AppendToSelectedLines(string suffix)
    {
        if (!TryGetSelectedLineRange(out var first, out var last))
        {
            SetStatus("先选中要处理的多行");
            return;
        }

        var lines = SelectedLineTexts(first, last);
        for (var index = 0; index < lines.Count; index++)
        {
            if (lines[index].Length > 0 && !lines[index].EndsWith(suffix, StringComparison.Ordinal))
            {
                lines[index] += suffix;
            }
        }

        var replacement = string.Join(Environment.NewLine, lines);
        _editor.Document.Replace(first.Offset, last.EndOffset - first.Offset, replacement);
        _editor.Select(first.Offset, replacement.Length);
    }

    /// <summary>把选中每行包成 SQL 单引号字符串，内部单引号翻倍。</summary>
    private void QuoteSelectedLines()
    {
        if (!TryGetSelectedLineRange(out var first, out var last))
        {
            SetStatus("先选中要转成字符串的多行");
            return;
        }

        var lines = SelectedLineTexts(first, last)
            .Select(line => "'" + line.Replace("'", "''", StringComparison.Ordinal) + "'")
            .ToList();
        var replacement = string.Join(Environment.NewLine, lines);
        _editor.Document.Replace(first.Offset, last.EndOffset - first.Offset, replacement);
        _editor.Select(first.Offset, replacement.Length);
    }

    /// <summary>把选中文本交给转换函数，结果整体替换并保持选中。</summary>
    private void TransformSelection(Func<string, string> transform, string action)
    {
        if (_editor.SelectionLength == 0)
        {
            SetStatus("先选中要" + action + "的文本");
            return;
        }

        var start = _editor.SelectionStart;
        var selected = _editor.SelectedText ?? string.Empty;
        var replaced = transform(selected);
        _editor.Document.Replace(start, selected.Length, replaced);
        _editor.Select(start, replaced.Length);
    }

    private void ToSnakeCase() =>
        TransformSelection(
            value => Regex.Replace(value.Trim().Replace('-', '_').Replace(' ', '_'), "([a-z0-9])([A-Z])", "$1_$2")
                .ToLowerInvariant(),
            "转 snake_case");

    private void ToUpperSnakeCase() =>
        TransformSelection(
            value => Regex.Replace(value.Trim().Replace('-', '_').Replace(' ', '_'), "([a-z0-9])([A-Z])", "$1_$2")
                .ToUpperInvariant(),
            "转 UPPER_SNAKE");

    private void ToCamelCase() => TransformSelection(value =>
    {
        var parts = Regex.Split(value.Trim(), "[_\\-\\s]+");
        var builder = new StringBuilder();
        for (var index = 0; index < parts.Length; index++)
        {
            if (parts[index].Length == 0)
            {
                continue;
            }

            var part = parts[index];
            builder.Append(index == 0
                ? char.ToLowerInvariant(part[0]) + part[1..]
                : char.ToUpperInvariant(part[0]) + part[1..]);
        }

        return builder.ToString();
    }, "转 camelCase");

    private void EscapeSqlText() =>
        TransformSelection(value => value.Replace("'", "''", StringComparison.Ordinal), "转义 SQL 字符串");

    private void UnescapeSqlText() =>
        TransformSelection(value => value.Replace("''", "'", StringComparison.Ordinal), "还原 SQL 字符串");

    private void TrimLeadingWhitespace()
    {
        if (!TryGetSelectedLineRange(out var first, out var last))
        {
            SetStatus("先选中要清理缩进的多行");
            return;
        }

        var lines = SelectedLineTexts(first, last).Select(static line => line.TrimStart()).ToList();
        var replacement = string.Join(Environment.NewLine, lines);
        _editor.Document.Replace(first.Offset, last.EndOffset - first.Offset, replacement);
        _editor.Select(first.Offset, replacement.Length);
    }

    private void CollapseBlankLines()
    {
        var text = _editor.Text ?? string.Empty;
        var collapsed = Regex.Replace(
            text,
            "([ \\t]*\\r?\\n){3,}",
            Environment.NewLine + Environment.NewLine);
        if (string.Equals(text, collapsed, StringComparison.Ordinal))
        {
            SetStatus("没有连续空行");
            return;
        }

        _editor.Text = collapsed;
        SetStatus("已压缩连续空行");
    }

    private void ToggleLineEndings()
    {
        var text = _editor.Text ?? string.Empty;
        var useCrLf = !text.Contains("\r\n", StringComparison.Ordinal);
        var normalized = text.Replace("\r\n", "\n", StringComparison.Ordinal);
        var converted = useCrLf
            ? normalized.Replace("\n", "\r\n", StringComparison.Ordinal)
            : normalized;
        var caret = Math.Clamp(_editor.TextArea.Caret.Offset, 0, converted.Length);
        _editor.Text = converted;
        _editor.TextArea.Caret.Offset = caret;
        SetStatus(useCrLf ? "已转为 CRLF" : "已转为 LF");
    }

    private void TabsToSpaces()
    {
        if (!TryGetSelectedLineRange(out var first, out var last))
        {
            SetStatus("先选中要转换缩进的多行");
            return;
        }

        var lines = SelectedLineTexts(first, last)
            .Select(static line => Regex.Replace(line, "^\\t+", match => new string(' ', match.Length * 4)))
            .ToList();
        var replacement = string.Join(Environment.NewLine, lines);
        _editor.Document.Replace(first.Offset, last.EndOffset - first.Offset, replacement);
        _editor.Select(first.Offset, replacement.Length);
    }

    private void SpacesToTabs()
    {
        if (!TryGetSelectedLineRange(out var first, out var last))
        {
            SetStatus("先选中要转换缩进的多行");
            return;
        }

        var lines = SelectedLineTexts(first, last)
            .Select(static line => Regex.Replace(line, "^((?:    )+)", match =>
                new string('\t', match.Length / 4)))
            .ToList();
        var replacement = string.Join(Environment.NewLine, lines);
        _editor.Document.Replace(first.Offset, last.EndOffset - first.Offset, replacement);
        _editor.Select(first.Offset, replacement.Length);
    }

    private void InsertLineBelow()
    {
        var line = _editor.Document.GetLineByNumber(_editor.TextArea.Caret.Line);
        var offset = line.EndOffset;
        _editor.Document.Insert(offset, Environment.NewLine);
        _editor.TextArea.Caret.Offset = offset + Environment.NewLine.Length;
    }

    private void InsertLineAbove()
    {
        var line = _editor.Document.GetLineByNumber(_editor.TextArea.Caret.Line);
        _editor.Document.Insert(line.Offset, Environment.NewLine);
        _editor.TextArea.Caret.Offset = line.Offset;
    }

    private void DeleteToLineEnd()
    {
        var line = _editor.Document.GetLineByNumber(_editor.TextArea.Caret.Line);
        var caret = _editor.TextArea.Caret.Offset;
        if (caret < line.EndOffset)
        {
            _editor.Document.Remove(caret, line.EndOffset - caret);
        }
    }

    private void TrimTrailingWhitespace()
    {
        var document = _editor.Document;
        var text = _editor.Text ?? string.Empty;
        var trimmed = Regex.Replace(text, "[ \t]+(?=\r?$)", string.Empty, RegexOptions.Multiline);
        if (string.Equals(text, trimmed, StringComparison.Ordinal))
        {
            SetStatus("没有行尾空白");
            return;
        }

        var caret = _editor.TextArea.Caret.Offset;
        _editor.Text = trimmed;
        _editor.TextArea.Caret.Offset = Math.Clamp(caret, 0, trimmed.Length);
        SetStatus("已清理行尾空白");
    }

    private void IndentSelection(bool outdent)
    {
        var document = _editor.Document;
        var first = document.GetLineByOffset(Math.Clamp(_editor.SelectionStart, 0, document.TextLength));
        var end = _editor.SelectionLength > 0
            ? Math.Clamp(_editor.SelectionStart + _editor.SelectionLength - 1, 0, document.TextLength)
            : first.EndOffset;
        var last = document.GetLineByOffset(end);
        for (var number = last.LineNumber; number >= first.LineNumber; number--)
        {
            var line = document.GetLineByNumber(number);
            if (line.Length == 0)
            {
                continue;
            }

            if (outdent)
            {
                var text = document.GetText(line.Offset, line.Length);
                var remove = text.StartsWith('\t') ? 1 : text.Length - text.TrimStart(' ').Length;
                if (remove > 4)
                {
                    remove = 4;
                }

                if (remove > 0)
                {
                    document.Remove(line.Offset, remove);
                }
            }
            else
            {
                document.Insert(line.Offset, "    ");
            }
        }

        var newFirst = document.GetLineByNumber(first.LineNumber);
        var newLast = document.GetLineByNumber(Math.Min(last.LineNumber, document.LineCount));
        _editor.Select(newFirst.Offset, Math.Max(0, newLast.EndOffset - newFirst.Offset));
    }

    private void SelectCurrentLine()
    {
        var line = _editor.Document.GetLineByNumber(_editor.TextArea.Caret.Line);
        _editor.Select(line.Offset, line.Length);
    }

    /// <summary>在光标上方复制整行，原行不动。</summary>
    private void DuplicateLineAbove()
    {
        var document = _editor.Document;
        var line = document.GetLineByNumber(_editor.TextArea.Caret.Line);
        var text = document.GetText(line.Offset, line.Length);
        document.Insert(line.Offset, text + Environment.NewLine);
        _editor.TextArea.Caret.Offset = line.Offset + text.Length;
    }

    private void ReverseSelectedLines()
    {
        var document = _editor.Document;
        if (_editor.SelectionLength == 0)
        {
            SetStatus("先选中要反转的多行");
            return;
        }

        var first = document.GetLineByOffset(_editor.SelectionStart);
        var last = document.GetLineByOffset(Math.Clamp(
            _editor.SelectionStart + _editor.SelectionLength - 1, 0, document.TextLength));
        if (last.LineNumber <= first.LineNumber)
        {
            SetStatus("至少选中两行才能反转");
            return;
        }

        var lines = new List<string>();
        for (var number = first.LineNumber; number <= last.LineNumber; number++)
        {
            var line = document.GetLineByNumber(number);
            lines.Add(document.GetText(line.Offset, line.Length));
        }

        lines.Reverse();
        var replacement = string.Join(Environment.NewLine, lines);
        document.Replace(first.Offset, last.EndOffset - first.Offset, replacement);
        _editor.Select(first.Offset, replacement.Length);
    }

    private void DeleteBlankLines()
    {
        var text = _editor.Text ?? string.Empty;
        var lines = text.ReplaceLineEndings("\n").Split('\n');
        var kept = lines.Where((line, index) => line.Trim().Length > 0 || index == lines.Length - 1).ToList();
        var result = string.Join(Environment.NewLine, kept);
        if (string.Equals(text, result, StringComparison.Ordinal))
        {
            SetStatus("没有空白行");
            return;
        }

        _editor.Text = result;
        SetStatus("已删除空白行");
    }

    /// <summary>光标在括号上或紧邻括号时，跳到匹配的另一半。</summary>
    private void GoToMatchingBracket()
    {
        var text = _editor.Text ?? string.Empty;
        var caret = Math.Clamp(_editor.TextArea.Caret.Offset, 0, Math.Max(0, text.Length - 1));
        var index = -1;
        if (caret < text.Length && IsBracket(text[caret]))
        {
            index = caret;
        }
        else if (caret > 0 && IsBracket(text[caret - 1]))
        {
            index = caret - 1;
        }

        if (index < 0)
        {
            SetStatus("光标不在括号上");
            return;
        }

        var open = text[index] switch
        {
            ')' => '(',
            ']' => '[',
            '}' => '{',
            var value => value,
        };
        var close = open switch { '(' => ')', '[' => ']', '{' => '}', _ => '\0' };
        var forward = text[index] == open;
        var depth = 0;
        for (var offset = index; offset >= 0 && offset < text.Length; offset += forward ? 1 : -1)
        {
            var character = text[offset];
            if (character == open)
            {
                depth += forward ? 1 : -1;
            }
            else if (character == close)
            {
                depth += forward ? -1 : 1;
            }

            if (depth == 0 && offset != index)
            {
                _editor.TextArea.Caret.Offset = offset;
                _editor.Focus();
                SetStatus("已跳到匹配括号");
                return;
            }
        }

        SetStatus("没有找到匹配括号", error: true);
    }

    private static bool IsBracket(char value) => value is '(' or ')' or '[' or ']' or '{' or '}';

    private async Task GoToEditorLineAsync()
    {
        var document = _editor.Document;
        var text = await PromptWindow.ShowAsync(
            this,
            "转到行",
            "行号（1 - " + document.LineCount + "）",
            _editor.TextArea.Caret.Line.ToString(),
            "转到",
            "只移动光标，不修改文本。");
        if (text is null)
        {
            return;
        }

        if (!int.TryParse(text, out var number) || number < 1 || number > document.LineCount)
        {
            SetStatus("行号超出范围：1 - " + document.LineCount, error: true);
            return;
        }

        var line = document.GetLineByNumber(number);
        _editor.Select(line.Offset, line.Length);
        _editor.Focus();
        SetStatus("已定位到第 " + number + " 行");
    }

    private TextRange? CurrentStatementRange()
    {
        var text = _editor.Text ?? string.Empty;
        var caret = _editor.TextArea.Caret.Offset;
        var statements = StatementSplitter.Split(text);
        foreach (var statement in statements)
        {
            if (caret >= statement.Start && caret <= statement.Start + statement.Length)
            {
                return statement;
            }
        }

        return statements.Count > 0 ? statements[^1] : null;
    }

    private void SelectCurrentStatement()
    {
        if (CurrentStatementRange() is not { } range)
        {
            return;
        }

        _editor.Select(range.Start, range.Length);
        _editor.Focus();
        SetStatus("已选中当前语句");
    }

    private async Task CopyCurrentStatementAsync()
    {
        if (CurrentStatementRange() is not { } range)
        {
            return;
        }

        var text = range.Slice(_editor.Text ?? string.Empty);
        var copied = await ClipboardText.SetAsync(this, text);
        SetStatus(copied ? "已复制当前语句" : "复制失败：剪贴板不可用", error: !copied);
    }
}
