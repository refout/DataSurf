namespace DataSurf.Editor;

/// <summary>补全候选。来源可以是元数据、关键字或文档内符号，编辑器不区分。</summary>
public sealed record CompletionItem(string Text, string Kind, string? Detail = null, int Rank = 0);

/// <summary>补全请求的上下文。结构层算好的子句归属与别名由 core 填进来。</summary>
public sealed record CompletionRequest(
    string Text,
    int CaretOffset,
    string? ConnectionName,
    string? Container,
    string? Clause = null);

public interface ICompletionProvider
{
    Task<IReadOnlyList<CompletionItem>> GetAsync(CompletionRequest request, CancellationToken cancellationToken);
}

/// <summary>编辑器自身的状态，与具体控件无关，便于无头测试。</summary>
public sealed class EditorState
{
    public int CaretOffset { get; set; }

    public int SelectionLength { get; set; }

    public int Version { get; private set; }

    public void OnTextChanged() => Version++;
}
