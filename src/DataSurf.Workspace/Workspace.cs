using DataSurf.Abstractions;

namespace DataSurf.Workspace;

/// <summary>文档模型。版本号用于让诊断与结果跟着文本一起失效。</summary>
public sealed class DocumentModel
{
    private string _text = string.Empty;

    /// <summary>创建文档模型；标题缺省为 "query"。</summary>
    /// <param name="title">文档标题，可为 null。</param>
    public DocumentModel(string? title = null)
    {
        Title = title ?? "query";
    }

    /// <summary>文档标题。</summary>
    public string Title { get; }

    /// <summary>文本版本号，每次写入递增，用于让跟随文本的缓存与诊断失效。</summary>
    public int Version { get; private set; }

    /// <summary>当前文档文本。</summary>
    public string Text => _text;

    /// <summary>文本相对上次保存是否有未保存改动。</summary>
    public bool IsDirty { get; private set; }

    /// <summary>文本发生变化时触发。</summary>
    public event EventHandler? Changed;

    /// <summary>用新文本替换现有文本，版本号递增并标记为未保存。</summary>
    /// <param name="text">新的文档文本。</param>
    public void SetText(string text)
    {
        if (string.Equals(_text, text, StringComparison.Ordinal))
        {
            return;
        }

        _text = text;
        Version++;
        IsDirty = true;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>标记当前文本已保存，清除未保存状态。</summary>
    public void MarkSaved() => IsDirty = false;
}

/// <summary>智能体意图。界面只按意图渲染，不关心是谁生成的。</summary>
public sealed record AgentIntent(string Kind, string Payload, string Source = "agent", bool RequiresConfirmation = false);

/// <summary>意图总线：桌面端与智能体端唯一的共享通道，两者不互相引用。</summary>
public sealed class IntentBus
{
    /// <summary>有新意图发布时触发。</summary>
    public event EventHandler<AgentIntent>? Published;

    /// <summary>把一条意图发布给订阅方。</summary>
    /// <param name="intent">要发布的智能体意图。</param>
    public void Publish(AgentIntent intent) => Published?.Invoke(this, intent);
}

/// <summary>工作区上下文：当前连接与当前库，供补全、检查与智能体共用。</summary>
public sealed class WorkspaceContext
{
    /// <summary>当前连接名称。</summary>
    public string? ConnectionName { get; set; }

    /// <summary>当前 provider 标识。</summary>
    public string? ProviderId { get; set; }

    /// <summary>当前所在容器（schema、命名空间等）。</summary>
    public string? Container { get; set; }

    /// <summary>当前连接的完整配置。</summary>
    public ConnectionProfile? Profile { get; set; }
}
