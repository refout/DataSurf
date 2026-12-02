using System;
using Avalonia.Media;
using AvaloniaEdit.CodeCompletion;

namespace EditorProbe;

public sealed class SimpleCompletionData : ICompletionData
{
    private readonly string _text;

    public SimpleCompletionData(string text) => _text = text;

    public IImage? Image => null;

    public string Text => _text;

    public object Content => _text;

    public object Description => "列";

    public double Priority => 0;

    public void Complete(AvaloniaEdit.Editing.TextArea textArea, AvaloniaEdit.Document.ISegment completionSegment, EventArgs insertionRequestEventArgs)
    {
        textArea.Document.Replace(completionSegment, Text);
    }
}
