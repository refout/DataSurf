using DataSurf.Abstractions;

namespace DataSurf.Workspace;

/// <summary>文档模型。版本号用于让诊断与结果跟着文本一起失效。</summary>
public sealed class DocumentModel
{
    private string _text = string.Empty;

    public DocumentModel(string? title = null)
    {
        Title = title ?? "query";
    }

    public string Title { get; }

    public int Version { get; private set; }

    public string Text => _text;

    public bool IsDirty { get; private set; }

    public event EventHandler? Changed;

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

    public void MarkSaved() => IsDirty = false;
}

/// <summary>智能体意图。界面只按意图渲染，不关心是谁生成的。</summary>
public sealed record AgentIntent(string Kind, string Payload, string Source = "agent", bool RequiresConfirmation = false);

/// <summary>意图总线：桌面端与智能体端唯一的共享通道，两者不互相引用。</summary>
public sealed class IntentBus
{
    public event EventHandler<AgentIntent>? Published;

    public void Publish(AgentIntent intent) => Published?.Invoke(this, intent);
}

/// <summary>工作区上下文：当前连接与当前库，供补全、检查与智能体共用。</summary>
public sealed class WorkspaceContext
{
    public string? ConnectionName { get; set; }

    public string? ProviderId { get; set; }

    public string? Container { get; set; }

    public ConnectionProfile? Profile { get; set; }
}
