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

/// <summary>补全提供方：按请求上下文产出补全候选列表。</summary>
public interface ICompletionProvider
{
    /// <summary>获取当前上下文的补全候选。</summary>
    /// <param name="request">补全请求上下文。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>候选列表。</returns>
    Task<IReadOnlyList<CompletionItem>> GetAsync(CompletionRequest request, CancellationToken cancellationToken);
}

/// <summary>编辑器自身的状态，与具体控件无关，便于无头测试。</summary>
public sealed class EditorState
{
    /// <summary>光标在文本中的偏移量。</summary>
    public int CaretOffset { get; set; }

    /// <summary>当前选中文本的长度。</summary>
    public int SelectionLength { get; set; }

    /// <summary>文本版本号，每次改动递增，用于让跟随文本的补全与诊断失效。</summary>
    public int Version { get; private set; }

    /// <summary>通知文本已变化，递增版本号。</summary>
    public void OnTextChanged() => Version++;
}
