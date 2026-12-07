using Avalonia.Media;
using AvaloniaEdit.CodeCompletion;
using AvaloniaEdit.Document;
using AvaloniaEdit.Editing;
using DataSurf.Core.Editor;
using DataSurf.Editor;

namespace DataSurf.Desktop.Editors;
/// <summary>AvaloniaEdit 的候选条目。只带文本与类别，不挂图标资源。</summary>
internal sealed class SqlCompletionData : ICompletionData
{
    private readonly string _kind;
    private readonly string? _detail;

    public SqlCompletionData(CompletionItem item)
    {
        Text = item.Text;
        _kind = item.Kind;
        _detail = item.Detail;
    }

    public IImage? Image => null;

    public string Text { get; }

    public object Content => Text;

    public object Description => _detail is null ? _kind : _kind + " · " + _detail;

    public double Priority => _kind switch
    {
        "column" => 0,
        "table" => 1,
        _ => 2
    };

    public void Complete(TextArea textArea, ISegment completionSegment, EventArgs insertionRequestEventArgs)
    {
        var suffix = CompletionInsertSuffix.ForKind(_kind);
        textArea.Document.Replace(completionSegment, Text + suffix);
        textArea.Caret.Offset = completionSegment.Offset + Text.Length + suffix.Length;
    }
}
