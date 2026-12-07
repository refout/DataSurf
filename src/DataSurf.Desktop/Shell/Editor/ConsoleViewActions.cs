using System.Globalization;
using System.Text;
using Avalonia.Controls;
using AvaloniaEdit.Folding;

namespace DataSurf.Desktop.Shell.Chrome;
/// <summary>
/// 控制台视图动作：DBMS 输出面板、清空输出、转 JSON、折叠同类行、页签标题缩短。
/// </summary>
internal sealed partial class ShellWindow
{
    private const int ShortenTabTitleMax = 24;

    private bool _shortenTabTitles;
    private FoldingManager? _consoleFoldingManager;
    private int _foldedRangeCount;
    private string? _lastJsonLiteral;

    /// <summary>Console.DbmsOutput：切到输出面板；空面板先放一行标记。</summary>
    private void ShowDbmsOutput()
    {
        ShowResultTab(ResultTab.Output);
        if (string.IsNullOrEmpty(_outputLog.Text))
        {
            AppendOutput("DBMS 输出：等待服务器返回消息");
        }
    }

    /// <summary>ConsoleView.ClearAll：清空输出面板全部内容。</summary>
    private void ClearConsoleOutput()
    {
        _outputLog.Text = string.Empty;
        SetStatus("已清空输出");
    }

    /// <summary>ConsoleView.ShowAsJsonAction：把选中内容（或当前行）转成 JSON 字符串字面量并回填。</summary>
    private string? ShowSelectionAsJson()
    {
        int start;
        int length;
        string raw;
        if (_editor.SelectionLength > 0)
        {
            start = _editor.SelectionStart;
            length = _editor.SelectionLength;
            raw = _editor.SelectedText ?? string.Empty;
        }
        else
        {
            var line = _editor.Document.GetLineByOffset(_editor.CaretOffset);
            start = line.Offset;
            length = line.Length;
            raw = _editor.Document.GetText(line.Offset, line.Length);
        }

        var literal = ToJsonLiteral(raw);
        _lastJsonLiteral = literal;
        _editor.Document.Replace(start, length, literal);
        SetStatus("已转为 JSON 字面量");
        return literal;
    }

    /// <summary>ConsoleView.FoldLinesLikeThis：折叠所有与当前行文本相同的连续行块。</summary>
    private int FoldLinesLikeThis()
    {
        var document = _editor.Document;
        var caretLine = document.GetLineByOffset(_editor.CaretOffset);
        var target = document.GetText(caretLine.Offset, caretLine.Length).Trim();
        if (target.Length == 0)
        {
            SetStatus("当前行没有可折叠的内容", error: true);
            _foldedRangeCount = 0;
            return 0;
        }

        var folds = new List<NewFolding>();
        int? blockStartOffset = null;
        var blockEndOffset = 0;
        for (var number = 1; number <= document.LineCount; number++)
        {
            var line = document.GetLineByNumber(number);
            var text = document.GetText(line.Offset, line.Length).Trim();
            var matches = text.Equals(target, StringComparison.Ordinal);
            if (matches)
            {
                if (blockStartOffset is null)
                {
                    blockStartOffset = line.Offset;
                }

                blockEndOffset = line.Offset + line.Length;
            }
            else if (blockStartOffset is { } startOffset)
            {
                folds.Add(new NewFolding(startOffset, blockEndOffset) { DefaultClosed = true });
                blockStartOffset = null;
            }
        }

        if (blockStartOffset is { } finalStart)
        {
            folds.Add(new NewFolding(finalStart, blockEndOffset) { DefaultClosed = true });
        }

        _consoleFoldingManager ??= FoldingManager.Install(_editor.TextArea);
        _consoleFoldingManager.UpdateFoldings(folds, -1);
        _foldedRangeCount = folds.Count;
        SetStatus("折叠同类行：" + _foldedRangeCount + " 块");
        return _foldedRangeCount;
    }

    /// <summary>Console.Toggle.Shorten.Tab.Titles：切换超长页签标题是否截断为省略号。</summary>
    private void ToggleShortenTabTitles()
    {
        _shortenTabTitles = !_shortenTabTitles;
        foreach (var doc in _queryDocs)
        {
            RefreshQueryHeader(doc);
        }

        SetStatus(_shortenTabTitles ? "已缩短页签标题" : "页签标题显示完整");
    }

    private MenuItem ShortenTabTitlesMenuItem()
    {
        var item = new MenuItem
        {
            Header = "缩短页签标题",
            ToggleType = MenuItemToggleType.CheckBox,
            IsChecked = _shortenTabTitles,
        };
        item.Click += (_, _) => ToggleShortenTabTitles();
        return item;
    }

    internal string OutputTextForTest => _outputLog.Text ?? string.Empty;

    internal bool ShortenTitlesForTest => _shortenTabTitles;

    internal int FoldedRangeCountForTest => _foldedRangeCount;

    internal string? LastJsonLiteralForTest => _lastJsonLiteral;

    internal void ShowDbmsOutputForTest() => ShowDbmsOutput();

    internal void ClearConsoleOutputForTest() => ClearConsoleOutput();

    internal string? ShowSelectionAsJsonForTest() => ShowSelectionAsJson();

    internal int FoldLinesLikeThisForTest() => FoldLinesLikeThis();

    internal void ToggleShortenTabTitlesForTest() => ToggleShortenTabTitles();

    internal void SelectAllEditorForTest() => _editor.SelectAll();

    /// <summary>手工转 JSON 字符串字面量；AOT 下不走反射序列化。</summary>
    private static string ToJsonLiteral(string value)
    {
        var builder = new StringBuilder(value.Length + 2);
        builder.Append('"');
        foreach (var ch in value)
        {
            switch (ch)
            {
                case '"':
                    builder.Append("\\\"");
                    break;
                case '\\':
                    builder.Append("\\\\");
                    break;
                case '\n':
                    builder.Append("\\n");
                    break;
                case '\r':
                    builder.Append("\\r");
                    break;
                case '\t':
                    builder.Append("\\t");
                    break;
                default:
                    if (ch < 0x20)
                    {
                        builder.Append("\\u");
                        builder.Append(((int)ch).ToString("x4", CultureInfo.InvariantCulture));
                    }
                    else
                    {
                        builder.Append(ch);
                    }

                    break;
            }
        }

        builder.Append('"');
        return builder.ToString();
    }
}
