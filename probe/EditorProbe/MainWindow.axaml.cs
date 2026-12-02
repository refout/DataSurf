using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using AvaloniaEdit.Document;
using AvaloniaEdit.Rendering;

namespace EditorProbe;

public partial class MainWindow : Window
{
    private static readonly HashSet<string> Keywords = new(StringComparer.OrdinalIgnoreCase)
    {
        "select", "from", "where", "and", "or", "not", "null", "insert", "into", "values",
        "update", "set", "delete", "join", "left", "right", "inner", "outer", "on", "group",
        "by", "order", "having", "limit", "offset", "as", "distinct", "count", "sum", "avg",
        "min", "max", "true", "false", "create", "table", "drop", "alter", "with", "case",
        "when", "then", "else", "end", "asc", "desc", "is", "in", "like", "between"
    };

    private static readonly Dictionary<string, string[]> Schema = new(StringComparer.OrdinalIgnoreCase)
    {
        ["users"] = new[] { "id", "name", "email", "status", "is_active", "created_at" }
    };

    private readonly List<Mark> _marks = new();

    public MainWindow()
    {
        InitializeComponent();

        Editor.Text = "select * from users where nsme = '111';";
        Editor.TextArea.TextView.LineTransformers.Add(new MarkTransformer(_marks));

        CheckButton.Click += (_, _) => RunCheck();
        CompleteButton.Click += (_, _) => ShowCandidates();
    }

    private sealed class Mark
    {
        public int Start;
        public int Length;
        public string Message = string.Empty;
        public bool IsError = true;
    }

    private void RunCheck()
    {
        _marks.Clear();
        var text = Editor.Text ?? string.Empty;

        var quoted = QuotedRanges(text);

        // 1. 表与别名
        var scope = new List<string[]>();
        var tableNames = new List<string>();
        var aliases = new List<string>();

        foreach (Match m in Regex.Matches(text, @"\bfrom\s+([A-Za-z_]\w*)(?:\s+(?:as\s+)?([A-Za-z_]\w*))?", RegexOptions.IgnoreCase))
        {
            var table = m.Groups[1].Value;
            tableNames.Add(table);

            if (Schema.TryGetValue(table, out var cols))
            {
                scope.Add(cols);
            }
            else
            {
                _marks.Add(new Mark { Start = m.Groups[1].Index, Length = table.Length, Message = "未在当前连接中找到该对象" });
            }

            var alias = m.Groups[2].Value;
            if (!string.IsNullOrEmpty(alias) && !Keywords.Contains(alias))
            {
                aliases.Add(alias);
            }
        }

        var columns = scope.SelectMany(x => x).ToHashSet(StringComparer.OrdinalIgnoreCase);

        // 2. 标识符逐个判定
        foreach (Match m in Regex.Matches(text, @"[A-Za-z_]\w*"))
        {
            var word = m.Value;
            if (Keywords.Contains(word)) continue;
            if (tableNames.Contains(word, StringComparer.OrdinalIgnoreCase)) continue;
            if (aliases.Contains(word, StringComparer.OrdinalIgnoreCase)) continue;
            if (IsInside(quoted, m.Index)) continue;

            // 点号后的限定列，探针里按同一作用域判定
            if (columns.Contains(word) || columns.Count == 0) continue;

            var suggestion = Nearest(word, columns);
            _marks.Add(new Mark
            {
                Start = m.Index,
                Length = word.Length,
                Message = suggestion is null ? "列名不存在" : $"列名不存在，是否想写 {suggestion}",
                IsError = true
            });
        }

        Editor.TextArea.TextView.InvalidateVisual();

        StatusText.Text = _marks.Count == 0
            ? "检查完成：零诊断"
            : $"检查完成：{_marks.Count} 处 · " + string.Join("；", _marks.Select(x => text.Substring(x.Start, x.Length) + " → " + x.Message));
    }

    private void ShowCandidates()
    {
        var text = Editor.Text ?? string.Empty;
        var tableMatch = Regex.Match(text, @"\bfrom\s+([A-Za-z_]\w*)", RegexOptions.IgnoreCase);
        if (!tableMatch.Success || !Schema.TryGetValue(tableMatch.Groups[1].Value, out var cols))
        {
            StatusText.Text = "补全：未识别到表";
            return;
        }

        StatusText.Text = "补全候选：" + string.Join("、" , cols);
    }

    private static List<(int Start, int End)> QuotedRanges(string text)
    {
        var result = new List<(int, int)>();
        var open = -1;
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] != '\'') continue;
            if (open < 0) open = i;
            else { result.Add((open, i)); open = -1; }
        }

        if (open >= 0) result.Add((open, text.Length - 1));
        return result;
    }

    private static bool IsInside(List<(int Start, int End)> ranges, int index) =>
        ranges.Any(r => index >= r.Start && index <= r.End);

    private static string? Nearest(string word, HashSet<string> candidates)
    {
        string? best = null;
        var bestDistance = 3;
        foreach (var c in candidates)
        {
            var d = Distance(word.ToLowerInvariant(), c.ToLowerInvariant());
            if (d < bestDistance) { bestDistance = d; best = c; }
        }

        return best;
    }

    private static int Distance(string a, string b)
    {
        var dp = new int[a.Length + 1, b.Length + 1];
        for (var i = 0; i <= a.Length; i++) dp[i, 0] = i;
        for (var j = 0; j <= b.Length; j++) dp[0, j] = j;
        for (var i = 1; i <= a.Length; i++)
        for (var j = 1; j <= b.Length; j++)
        {
            var cost = a[i - 1] == b[j - 1] ? 0 : 1;
            dp[i, j] = Math.Min(Math.Min(dp[i - 1, j] + 1, dp[i, j - 1] + 1), dp[i - 1, j - 1] + cost);
        }

        return dp[a.Length, b.Length];
    }

    private sealed class MarkTransformer : DocumentColorizingTransformer
    {
        private readonly List<Mark> _marks;
        private static readonly IBrush ErrorBrush = new SolidColorBrush(Color.Parse("#ff7b72"));

        public MarkTransformer(List<Mark> marks) => _marks = marks;

        protected override void ColorizeLine(DocumentLine line)
        {
            foreach (var mark in _marks)
            {
                var start = Math.Max(mark.Start, line.Offset);
                var end = Math.Min(mark.Start + mark.Length, line.EndOffset);
                if (start >= end) continue;

                ChangeLinePart(start, end, element =>
                {
                    element.TextRunProperties.SetForegroundBrush(ErrorBrush);
                });
            }
        }
    }
}
