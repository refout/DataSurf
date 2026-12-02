using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Media;
using AvaloniaEdit.CodeCompletion;
using AvaloniaEdit.Document;
using AvaloniaEdit.Rendering;

namespace EditorProbe;

public partial class MainWindow : Window
{
    private IReadOnlyList<Diagnostic> _diagnostics = Array.Empty<Diagnostic>();

    /// <summary>当前连接的元数据快照；产品里由元数据缓存替换，检查与补全共用同一份。</summary>
    public IReadOnlyDictionary<string, string[]> Schema { get; set; } = SqlCheck.DefaultSchema;

    public MainWindow()
    {
        InitializeComponent();

        Editor.Text = "select * from users where nsme = '111';";
        Editor.TextArea.TextView.LineTransformers.Add(new DiagnosticTransformer(() => _diagnostics));

        // 文档一变，旧诊断立即失效：不允许用过期区间给新文本染色
        Editor.TextChanged += (_, _) =>
        {
            if (_diagnostics.Count > 0)
            {
                _diagnostics = Array.Empty<Diagnostic>();
                Editor.TextArea.TextView.InvalidateVisual();
            }

            StatusText.Text = string.Empty;
        };

        CheckButton.Click += (_, _) => RunCheck();
        CompleteButton.Click += (_, _) => ShowCompletion();
    }

    public IReadOnlyList<Diagnostic> RunCheck()
    {
        var text = Editor.Text ?? string.Empty;
        _diagnostics = SqlCheck.Run(text, Schema);
        Editor.TextArea.TextView.InvalidateVisual();

        StatusText.Text = _diagnostics.Count == 0
            ? "检查完成：零诊断"
            : "检查完成：" + _diagnostics.Count + " 处 · " +
              string.Join("；", _diagnostics.Select(d => d.Word + " → " + d.Message));

        return _diagnostics;
    }

    public CompletionWindow? ShowCompletion()
    {
        var text = Editor.Text ?? string.Empty;
        var match = System.Text.RegularExpressions.Regex.Match(text, @"\bfrom\s+([A-Za-z_]\w*)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        if (!match.Success || !Schema.TryGetValue(match.Groups[1].Value, out var cols))
        {
            StatusText.Text = "补全：未识别到表";
            return null;
        }

        var window = new CompletionWindow(Editor.TextArea);
        foreach (var col in cols)
        {
            window.CompletionList.CompletionData.Add(new SimpleCompletionData(col));
        }

        window.Show();
        return window;
    }

    private sealed class DiagnosticTransformer : DocumentColorizingTransformer
    {
        private static readonly IBrush ErrorBrush = new SolidColorBrush(Color.Parse("#ff7b72"));
        private readonly Func<IReadOnlyList<Diagnostic>> _source;

        public DiagnosticTransformer(Func<IReadOnlyList<Diagnostic>> source) => _source = source;

        protected override void ColorizeLine(DocumentLine line)
        {
            foreach (var item in _source())
            {
                var start = Math.Max(item.Start, line.Offset);
                var end = Math.Min(item.Start + item.Length, line.EndOffset);
                if (start >= end) continue;

                ChangeLinePart(start, end, element => element.TextRunProperties.SetForegroundBrush(ErrorBrush));
            }
        }
    }
}
