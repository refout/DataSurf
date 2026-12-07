using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using DataSurf.Core;
using DataSurf.Editor;

namespace DataSurf.Desktop.Shell.Chrome;
/// <summary>
/// 查找替换、文本变换、格式化与编辑器视图开关。
/// </summary>
internal sealed partial class ShellWindow
{
    private void ApplyTextTransform(TextTransform transform)
    {
        var selection = _editor.TextArea.Selection;
        if (selection.IsEmpty)
        {
            SetStatus("先选中要处理的文本", error: true);
            return;
        }

        var start = selection.SurroundingSegment.Offset;
        var length = selection.SurroundingSegment.Length;
        var source = selection.GetText();
        var result = transform.Run(source);
        _editor.Document.Replace(start, length, result);
        _editor.Select(start, result.Length);
        _editor.TextArea.Caret.Offset = start + result.Length;
        _editor.Focus();
        SetStatus("已执行：" + transform.Title);
    }

    /// <summary>自检：63 个文本变换全部跑一遍，统计不抛异常且输出非空的数量。</summary>
    internal string DebugTextTransforms()
    {
        var ok = 0;
        var changed = 0;
        var failed = new List<string>();
        const string sample = "Hello, world!\norder_item 42 user@example.com https://example.com\n192.168.1.1 550e8400-e29b-41d4-a716-446655440000 2026-12-05 12:34:56 #a1b2c3\n{\"key\":1} (inner) 'quoted'";
        foreach (var transform in TextTransformCatalog.All)
        {
            try
            {
                var result = transform.Run(sample);
                if (result.Length > 0)
                {
                    ok++;
                }
                else
                {
                    failed.Add(transform.Title);
                }

                if (!string.Equals(result, sample, StringComparison.Ordinal))
                {
                    changed++;
                }
            }
            catch (Exception)
            {
                failed.Add(transform.Title + "!");
            }
        }

        return "TEXT=" + ok + "/" + TextTransformCatalog.All.Count + " CHANGED=" + changed +
               " DUP=" + TextTransformCatalog.All.GroupBy(static transform => transform.Title).Count(group => group.Count() > 1) +
               (failed.Count == 0 ? string.Empty : " FAILED=" + string.Join(",", failed));
    }

    private void InsertSqlTemplate(SqlTemplate template)
    {
        var start = _editor.SelectionStart;
        if (_editor.SelectionLength > 0)
        {
            _editor.Document.Remove(start, _editor.SelectionLength);
        }

        var line = _editor.Document.GetLineByOffset(Math.Clamp(start, 0, _editor.Document.TextLength));
        var lineText = _editor.Document.GetText(line.Offset, line.Length);
        var indent = new string(' ', lineText.Length - lineText.TrimStart(' ').Length);
        var body = template.Body.ReplaceLineEndings("\n");
        var lines = body.Split('\n');
        for (var index = 1; index < lines.Length; index++)
        {
            if (lines[index].Length > 0)
            {
                lines[index] = indent + lines[index];
            }
        }

        body = string.Join(Environment.NewLine, lines);
        var marker = body.IndexOf("$0", StringComparison.Ordinal);
        if (marker >= 0)
        {
            body = body.Remove(marker, 2);
        }

        _editor.Document.Insert(start, body);
        _editor.TextArea.Caret.Offset = start + (marker >= 0 ? marker : body.Length);
        _editor.Focus();
        SetStatus("已插入模板：" + template.Title);
    }

    private Border BuildFindBar()
    {
        _findBox = new TextBox
        {
            PlaceholderText = "查找",
            Width = 220,
            Height = 26,
            FontSize = 12,
            VerticalContentAlignment = VerticalAlignment.Center,
        };
        _replaceBox = new TextBox
        {
            PlaceholderText = "替换为",
            Width = 220,
            Height = 26,
            FontSize = 12,
            VerticalContentAlignment = VerticalAlignment.Center,
        };
        _findStatus = new TextBlock
        {
            FontSize = 11,
            Foreground = Palette.Muted,
            VerticalAlignment = VerticalAlignment.Center,
            MinWidth = 54,
        };
        _findCase = new CheckBox { Content = "Aa", FontSize = 11, VerticalAlignment = VerticalAlignment.Center };
        ToolTip.SetTip(_findCase, "区分大小写");
        _findRegex = new CheckBox { Content = ".*", FontSize = 11, VerticalAlignment = VerticalAlignment.Center };
        ToolTip.SetTip(_findRegex, "正则表达式");
        _findWhole = new CheckBox { Content = "全词", FontSize = 11, VerticalAlignment = VerticalAlignment.Center };
        ToolTip.SetTip(_findWhole, "全词匹配");
        _findSelection = new CheckBox { Content = "选区", FontSize = 11, VerticalAlignment = VerticalAlignment.Center };
        ToolTip.SetTip(_findSelection, "仅在当前选区内查找替换");

        Button Step(string glyph, string tip, Action action)
        {
            var button = new Button
            {
                Content = glyph,
                Width = glyph.Length > 1 ? 48 : 26,
                Height = 24,
                FontSize = 12,
                Padding = new Thickness(0),
                Classes = { "icon" },
            };
            ToolTip.SetTip(button, tip);
            button.Click += (_, _) => action();
            return button;
        }

        var close = Step("×", "关闭查找", CloseFindBar);
        close.Margin = new Thickness(6, 0, 0, 0);

        var firstRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new TextBlock
                {
                    Text = "查找",
                    FontSize = 12,
                    Foreground = Palette.Muted,
                    VerticalAlignment = VerticalAlignment.Center,
                },
                _findBox,
                Step("↑", "上一个（Shift+F3）", () => FindNext(forward: false)),
                Step("↓", "下一个（F3）", () => FindNext(forward: true)),
                _findStatus,
                _findCase,
                _findRegex,
                _findWhole,
                _findSelection,
                close,
            },
        };

        var replaceRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            Margin = new Thickness(0, 5, 0, 0),
            Children =
            {
                new TextBlock
                {
                    Text = "替换",
                    FontSize = 12,
                    Foreground = Palette.Muted,
                    VerticalAlignment = VerticalAlignment.Center,
                    Width = 28,
                },
                _replaceBox,
                Step("替换", "替换当前匹配", ReplaceCurrentMatch),
                Step("全部", "替换全部匹配", ReplaceAllMatches),
            },
        };
        _findReplaceRow = replaceRow;

        _findBox.TextChanged += (_, _) =>
        {
            _findIndex = -1;
            RefreshFindMatches();
        };
        _findCase.IsCheckedChanged += (_, _) => RefreshFindMatches();
        _findRegex.IsCheckedChanged += (_, _) => RefreshFindMatches();
        _findWhole.IsCheckedChanged += (_, _) => RefreshFindMatches();
        _findSelection.IsCheckedChanged += (_, _) => RefreshFindMatches();
        _findBox.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                e.Handled = true;
                FindNext(forward: !e.KeyModifiers.HasFlag(KeyModifiers.Shift));
            }
        };
        _replaceBox.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                e.Handled = true;
                ReplaceCurrentMatch();
            }
        };

        return new Border
        {
            Background = Palette.SurfaceAlt,
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(8, 5, 8, 6),
            IsVisible = false,
            Child = new StackPanel
            {
                Children = { firstRow, replaceRow },
            },
        };
    }

    private void ShowFind(bool replace)
    {
        if (_findBar is null)
        {
            return;
        }

        var selected = _editor.SelectedText ?? string.Empty;
        if (selected.Length is > 0 and < 200 && !selected.Contains('\n') && !selected.Contains('\r'))
        {
            _findBox.Text = selected;
        }

        if (_findReplaceRow is not null)
        {
            _findReplaceRow.IsVisible = replace;
        }

        _findBar.IsVisible = true;
        _findBox.Focus();
        _findBox.SelectAll();
        RefreshFindMatches();
        if (!replace && _findMatches.Count > 0 && _findIndex < 0)
        {
            FindNext(forward: true);
        }
    }

    private void CloseFindBar()
    {
        if (_findBar is null)
        {
            return;
        }

        _findBar.IsVisible = false;
        _editor.Focus();
    }

    private Regex? BuildFindRegex(out string? error)
    {
        error = null;
        var pattern = _findBox.Text ?? string.Empty;
        if (pattern.Length == 0)
        {
            return null;
        }

        if (_findRegex.IsChecked != true)
        {
            pattern = Regex.Escape(pattern);
        }

        if (_findWhole.IsChecked == true)
        {
            pattern = "(?<![\\w])" + pattern + "(?![\\w])";
        }

        var options = RegexOptions.CultureInvariant | RegexOptions.Multiline;
        if (_findCase.IsChecked != true)
        {
            options |= RegexOptions.IgnoreCase;
        }

        try
        {
            return new Regex(pattern, options, TimeSpan.FromSeconds(1));
        }
        catch (ArgumentException)
        {
            error = "正则无效";
            _findStatus.Text = error;
            _findStatus.Foreground = Palette.Error;
            _findMatches.Clear();
            _findIndex = -1;
            return null;
        }
    }

    private void RefreshFindMatches()
    {
        _findMatches.Clear();
        _findIndex = -1;
        var regex = BuildFindRegex(out var error);
        if (regex is null)
        {
            if (error is null)
            {
                _findStatus.Text = string.Empty;
            }

            return;
        }

        var text = _editor.Text ?? string.Empty;
        var selection = CurrentSelectionRange();
        try
        {
            foreach (Match match in regex.Matches(text))
            {
                if (selection is { } range && !InSelection(match.Index, match.Length, range))
                {
                    continue;
                }

                _findMatches.Add((match.Index, match.Length));
            }
        }
        catch (RegexMatchTimeoutException)
        {
            _findStatus.Text = "匹配超时";
            _findStatus.Foreground = Palette.Error;
            return;
        }

        _findStatus.Foreground = Palette.Muted;
        _findStatus.Text = _findMatches.Count == 0 ? "无结果" : _findMatches.Count + " 项";
    }

    private void FindNext(bool forward)
    {
        if (_findBar?.IsVisible != true)
        {
            ShowFind(replace: false);
            return;
        }

        RefreshFindMatches();
        if (_findMatches.Count == 0)
        {
            return;
        }

        if (forward)
        {
            var reference = _editor.SelectionStart + _editor.SelectionLength;
            var next = _findMatches.FindIndex(match => match.Start >= reference);
            _findIndex = next >= 0 ? next : 0;
        }
        else
        {
            var reference = _editor.SelectionStart;
            _findIndex = -1;
            for (var index = _findMatches.Count - 1; index >= 0; index--)
            {
                if (_findMatches[index].Start < reference)
                {
                    _findIndex = index;
                    break;
                }
            }

            if (_findIndex < 0)
            {
                _findIndex = _findMatches.Count - 1;
            }
        }

        var target = _findMatches[_findIndex];
        _editor.Select(target.Start, target.Length);
        _editor.TextArea.Caret.Offset = target.Start + target.Length;
        _editor.TextArea.Caret.BringCaretToView();
        _findStatus.Foreground = Palette.Muted;
        _findStatus.Text = (_findIndex + 1) + "/" + _findMatches.Count;
    }

    private void ReplaceCurrentMatch()
    {
        if (_findMatches.Count == 0 || _findIndex < 0 || _findIndex >= _findMatches.Count)
        {
            FindNext(forward: true);
        }

        if (_findMatches.Count == 0)
        {
            return;
        }

        var target = _findMatches[Math.Clamp(_findIndex, 0, _findMatches.Count - 1)];
        if (_editor.SelectionStart != target.Start || _editor.SelectionLength != target.Length)
        {
            _editor.Select(target.Start, target.Length);
        }

        _editor.Document.Replace(target.Start, target.Length, _replaceBox.Text ?? string.Empty);
        SetFindStatus("已替换 1 处");
        FindNext(forward: true);
    }

    private void ReplaceAllMatches()
    {
        var text = _editor.Text ?? string.Empty;
        var replacement = _replaceBox.Text ?? string.Empty;
        var selection = _findSelection.IsChecked == true ? CurrentSelectionRange() : null;

        if (selection is { Length: > 0 })
        {
            var options = new EditorSearchOptions(
                _findRegex.IsChecked == true,
                _findCase.IsChecked == true,
                _findWhole.IsChecked == true,
                SelectionOnly: true);
            var replaced = EditorSearchEngine.ReplaceAll(
                text, _findBox.Text ?? string.Empty, replacement, options, selection, out var replacedCount);
            if (replacedCount == 0)
            {
                SetFindStatus("没有匹配");
                return;
            }

            _editor.Document.Replace(0, _editor.Document.TextLength, replaced);
            SetFindStatus("已替换 " + replacedCount + " 处");
            RefreshFindMatches();
            return;
        }

        var regex = BuildFindRegex(out _);
        if (regex is null)
        {
            return;
        }

        var count = 0;
        string result;
        try
        {
            result = regex.Replace(text, _ =>
            {
                count++;
                return replacement;
            });
        }
        catch (RegexMatchTimeoutException)
        {
            SetFindStatus("替换超时", error: true);
            return;
        }

        if (count == 0)
        {
            SetFindStatus("没有匹配");
            return;
        }

        _editor.Document.Replace(0, _editor.Document.TextLength, result);
        SetFindStatus("已替换 " + count + " 处");
        RefreshFindMatches();
    }

    /// <summary>自检用：打开查找（可带替换行）浮层。</summary>
    internal void ShowFindForTest(bool replace) => ShowFind(replace);

    /// <summary>自检用：关闭查找浮层。</summary>
    internal void CloseFindBarForTest() => CloseFindBar();

    /// <summary>自检用：填充查找/替换框并刷新命中。</summary>
    internal void PopulateFindForTest(string find, string? replace)
    {
        _findBox.Text = find;
        if (replace is not null)
        {
            _replaceBox.Text = replace;
        }

        RefreshFindMatches();
    }

    private (int Start, int Length)? CurrentSelectionRange() =>
        _editor.SelectionLength > 0 ? (_editor.SelectionStart, _editor.SelectionLength) : null;

    private static bool InSelection(int start, int length, (int Start, int Length) range) =>
        start >= range.Start && start + length <= range.Start + range.Length;

    /// <summary>自检：逐项跑行操作与语句识别，返回可断言的文本快照。</summary>
    internal string DebugEditorOps()
    {
        var report = new List<string>();
        _editor.Text = "select 1;\nselect 2;\nselect 3;";
        _editor.TextArea.Caret.Offset = _editor.Text.IndexOf("select 2", StringComparison.Ordinal);
        DuplicateCurrentLine();
        report.Add("DUP=" + _editor.Text.Replace("\r", string.Empty).Replace("\n", "|"));
        DeleteCurrentLine();
        report.Add("DEL=" + _editor.Text.Replace("\r", string.Empty).Replace("\n", "|"));
        MoveCurrentLine(up: true);
        report.Add("UP=" + _editor.Text.Replace("\r", string.Empty).Replace("\n", "|"));
        MoveCurrentLine(up: false);
        report.Add("DOWN=" + _editor.Text.Replace("\r", string.Empty).Replace("\n", "|"));
        _editor.SelectAll();
        ToggleLineComment();
        report.Add("COMMENT=" + _editor.Text.Replace("\r", string.Empty).Replace("\n", "|"));
        ToggleLineComment();
        report.Add("UNCOMMENT=" + _editor.Text.Replace("\r", string.Empty).Replace("\n", "|"));

        _editor.Text = "select 1;\nselect 2;";
        _editor.TextArea.Caret.Offset = _editor.Text.IndexOf("select 2", StringComparison.Ordinal);
        var range = CurrentStatementRange();
        if (range is { } found)
        {
            report.Add("STMT=" + found.Start + "," + found.Length + "," + found.Slice(_editor.Text));
        }
        else
        {
            report.Add("STMT=none");
        }

        _editor.Text = "abc";
        _editor.Select(0, 3);
        DuplicateSelectionOrLine();
        report.Add("DUP_SEL=" + _editor.Text);

        _editor.Text = "select 1;";
        _editor.TextArea.Caret.Offset = 0;
        ToggleBlockComment();
        report.Add("BLOCK=" + _editor.Text);
        ToggleBlockComment();
        report.Add("UNBLOCK=" + _editor.Text);

        _editor.Text = "select name";
        _editor.Select(7, 4);
        ToggleCase();
        report.Add("CASE=" + _editor.Text);

        _editor.Text = "select 1" + Environment.NewLine + "from t";
        _editor.TextArea.Caret.Offset = 0;
        JoinLines();
        report.Add("JOIN=" + _editor.Text.ReplaceLineEndings("|"));

        _editor.Text = "select 1";
        _editor.TextArea.Caret.Offset = 6;
        SplitLine();
        report.Add("SPLIT=" + _editor.Text.ReplaceLineEndings("|"));

        _editor.Text = "b" + Environment.NewLine + "a" + Environment.NewLine + "c";
        _editor.SelectAll();
        SortSelectedLines();
        report.Add("SORT=" + _editor.Text.ReplaceLineEndings("|"));

        _editor.Text = "a  " + Environment.NewLine + "b\t" + Environment.NewLine;
        TrimTrailingWhitespace();
        report.Add("TRIM=" + _editor.Text.ReplaceLineEndings("|"));

        _editor.Text = "select a,b from t";
        _editor.SelectAll();
        FormatSelectionOrStatement();
        report.Add("FORMAT=" + _editor.Text.ReplaceLineEndings("|"));

        _editor.Text = "a" + Environment.NewLine + "b";
        _editor.SelectAll();
        IndentSelection(outdent: false);
        report.Add("INDENT=" + _editor.Text.ReplaceLineEndings("|"));
        IndentSelection(outdent: true);
        report.Add("OUTDENT=" + _editor.Text.ReplaceLineEndings("|"));

        _editor.Text = "a" + Environment.NewLine + "b";
        _editor.TextArea.Caret.Offset = _editor.Document.GetLineByNumber(2).Offset;
        SelectCurrentLine();
        report.Add("LINE=" + (_editor.SelectedText ?? string.Empty));

        _editor.Text = "a" + Environment.NewLine + "b";
        _editor.TextArea.Caret.Offset = _editor.Document.GetLineByNumber(2).Offset;
        DuplicateLineAbove();
        report.Add("DUP_ABOVE=" + _editor.Text.ReplaceLineEndings("|"));

        _editor.Text = "a" + Environment.NewLine + "b" + Environment.NewLine + "c";
        _editor.SelectAll();
        ReverseSelectedLines();
        report.Add("REVERSE=" + _editor.Text.ReplaceLineEndings("|"));

        _editor.Text = "a" + Environment.NewLine + Environment.NewLine + "b" + Environment.NewLine + Environment.NewLine + "c";
        DeleteBlankLines();
        report.Add("BLANK=" + _editor.Text.ReplaceLineEndings("|"));

        _editor.Text = "select (1 + 2)";
        _editor.TextArea.Caret.Offset = _editor.Text.IndexOf('(');
        GoToMatchingBracket();
        report.Add("BRACKET=" + _editor.TextArea.Caret.Offset + ":" + _editor.Text[_editor.TextArea.Caret.Offset]);
        _editor.TextArea.Caret.Offset = _editor.Text.IndexOf(')');
        GoToMatchingBracket();
        report.Add("BRACKET_BACK=" + _editor.TextArea.Caret.Offset + ":" + _editor.Text[_editor.TextArea.Caret.Offset]);

        _editor.Text = "a" + Environment.NewLine + "b" + Environment.NewLine + "c";
        _editor.SelectAll();
        SortSelectedLines(descending: true);
        report.Add("SORT_DESC=" + _editor.Text.ReplaceLineEndings("|"));

        _editor.Text = "a" + Environment.NewLine + "b" + Environment.NewLine + "a" + Environment.NewLine + "c";
        _editor.SelectAll();
        RemoveDuplicateLines();
        report.Add("DEDUP=" + _editor.Text.ReplaceLineEndings("|"));

        _editor.Text = "a" + Environment.NewLine + "a" + Environment.NewLine + "b" + Environment.NewLine + "b"
                       + Environment.NewLine + "a";
        _editor.SelectAll();
        RemoveConsecutiveDuplicateLines();
        report.Add("DEDUP_CONSEC=" + _editor.Text.ReplaceLineEndings("|"));

        _editor.Text = "a" + Environment.NewLine + "b";
        _editor.SelectAll();
        AppendToSelectedLines(",");
        report.Add("COMMA=" + _editor.Text.ReplaceLineEndings("|"));

        _editor.Text = "a" + Environment.NewLine + "b";
        _editor.SelectAll();
        AppendToSelectedLines(";");
        report.Add("SEMI=" + _editor.Text.ReplaceLineEndings("|"));

        _editor.Text = "a" + Environment.NewLine + "o'brien";
        _editor.SelectAll();
        QuoteSelectedLines();
        report.Add("QUOTE=" + _editor.Text.ReplaceLineEndings("|"));

        _editor.Text = "a" + Environment.NewLine + "b";
        _editor.TextArea.Caret.Offset = 0;
        InsertLineBelow();
        report.Add("NEW_BELOW=" + _editor.Text.ReplaceLineEndings("|"));
        _editor.Text = "a" + Environment.NewLine + "b";
        _editor.TextArea.Caret.Offset = _editor.Document.GetLineByNumber(2).Offset + 1;
        InsertLineAbove();
        report.Add("NEW_ABOVE=" + _editor.Text.ReplaceLineEndings("|"));
        _editor.Text = "abc";
        _editor.TextArea.Caret.Offset = 1;
        DeleteToLineEnd();
        report.Add("DEL_END=" + _editor.Text);

        _editor.Text = "OrderItem";
        _editor.SelectAll();
        ToSnakeCase();
        report.Add("SNAKE=" + _editor.Text);
        _editor.Text = "orderItem";
        _editor.SelectAll();
        ToUpperSnakeCase();
        report.Add("UPPER_SNAKE=" + _editor.Text);
        _editor.Text = "order_item";
        _editor.SelectAll();
        ToCamelCase();
        report.Add("CAMEL=" + _editor.Text);
        _editor.Text = "o'brien";
        _editor.SelectAll();
        EscapeSqlText();
        report.Add("ESCAPE=" + _editor.Text);
        UnescapeSqlText();
        report.Add("UNESCAPE=" + _editor.Text);
        _editor.Text = "  a" + Environment.NewLine + "    b";
        _editor.SelectAll();
        TrimLeadingWhitespace();
        report.Add("TRIM_LEFT=" + _editor.Text.ReplaceLineEndings("|"));
        _editor.Text = "a" + Environment.NewLine + Environment.NewLine + Environment.NewLine + "b";
        CollapseBlankLines();
        report.Add("COLLAPSE=" + _editor.Text.ReplaceLineEndings("|"));
        _editor.Text = "a\nb";
        ToggleLineEndings();
        report.Add("EOL_CRLF=" + _editor.Text.Contains("\r\n", StringComparison.Ordinal));
        ToggleLineEndings();
        report.Add("EOL_LF=" + !_editor.Text.Contains("\r\n", StringComparison.Ordinal));
        _editor.Text = "\ta";
        _editor.SelectAll();
        TabsToSpaces();
        report.Add("TABS=" + _editor.Text);
        _editor.Text = "    a";
        _editor.SelectAll();
        SpacesToTabs();
        report.Add("SPACES=" + _editor.Text);

        return string.Join(Environment.NewLine, report);
    }

    internal string DebugFindReplace()
    {
        _editor.Text = "select a, A, ab, a1 from t";
        _editor.Select(0, 0);
        _findBox.Text = "a";
        _findCase.IsChecked = false;
        _findRegex.IsChecked = false;
        _findWhole.IsChecked = false;
        ShowFind(replace: true);
        var all = _findMatches.Count;
        _findCase.IsChecked = true;
        var caseSensitive = _findMatches.Count;
        _findWhole.IsChecked = true;
        var whole = _findMatches.Count;
        _findWhole.IsChecked = false;
        _findRegex.IsChecked = true;
        _findBox.Text = "a\\d";
        RefreshFindMatches();
        var regexCount = _findMatches.Count;
        _findRegex.IsChecked = false;
        _findCase.IsChecked = false;
        _findBox.Text = "a";
        RefreshFindMatches();
        _editor.Select(0, 0);
        _findIndex = -1;
        FindNext(forward: true);
        var navFirst = _editor.SelectionStart;
        FindNext(forward: true);
        var navSecond = _editor.SelectionStart;
        FindNext(forward: false);
        var navBack = _editor.SelectionStart;
        _replaceBox.Text = "x";
        ReplaceAllMatches();
        var replaced = _editor.Text;
        _editor.Text = "select a, A, ab, a1 from t";
        _editor.Select(0, 0);
        _findBox.Text = "a";
        _findIndex = -1;
        FindNext(forward: true);
        ReplaceCurrentMatch();
        var replacedOne = _editor.Text;
        _findBar!.IsVisible = true;
        return "ALL=" + all + " CASE=" + caseSensitive + " WHOLE=" + whole + " REGEX=" + regexCount +
               " NAV=" + navFirst + ">" + navSecond + ">" + navBack +
               " ALL_REPLACED=" + replaced + " ONE=" + replacedOne;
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

    /// <summary>自检钩子：格式化当前编辑器文本，等价菜单「格式化 SQL」。</summary>
    internal void FormatSqlForTest() => FormatSql();

    private void ZoomEditor(double delta)
    {
        _settings.EditorFontSize = Math.Clamp(_settings.EditorFontSize + delta, 9, 32);
        _editor.FontSize = _settings.EditorFontSize;
        _settings.Save();
        SetStatus("编辑器字号 " + _settings.EditorFontSize.ToString("0"));
    }

    private void ResetEditorZoom()
    {
        _settings.EditorFontSize = 13;
        _editor.FontSize = _settings.EditorFontSize;
        _settings.Save();
        SetStatus("编辑器字号已重置为 13");
    }

    private void ToggleLineNumbers()
    {
        _settings.ShowLineNumbers = !_settings.ShowLineNumbers;
        _editor.ShowLineNumbers = _settings.ShowLineNumbers;
        _settings.Save();
        SetStatus(_settings.ShowLineNumbers ? "已显示行号" : "已隐藏行号");
    }

    private void ToggleCurrentLineHighlight()
    {
        _editor.Options.HighlightCurrentLine = !_editor.Options.HighlightCurrentLine;
        _editor.TextArea.TextView.InvalidateVisual();
        SetStatus(_editor.Options.HighlightCurrentLine ? "已高亮当前行" : "已取消当前行高亮");
    }
}
