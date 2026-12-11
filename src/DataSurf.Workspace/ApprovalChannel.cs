using System.Diagnostics;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;

namespace DataSurf.Workspace;

/// <summary>一次审批请求：谁、在哪个连接上、要写什么。</summary>
public sealed record ApprovalRequest(string Connection, string Statement, string Source);

/// <summary>审批结论；超时按拒绝处理，理由会一起进审计。</summary>
public sealed record ApprovalDecision(bool Allowed, string Reason)
{
    /// <summary>构造拒绝结论，理由一并进审计。</summary>
    /// <param name="reason">拒绝原因。</param>
    /// <returns>拒绝的审批结论。</returns>
    public static ApprovalDecision Deny(string reason) => new(false, reason);

    /// <summary>构造批准结论。</summary>
    /// <param name="reason">批准理由，默认“已批准”。</param>
    /// <returns>批准的审批结论。</returns>
    public static ApprovalDecision Allow(string reason = "已批准") => new(true, reason);
}

/// <summary>
/// 智能体写操作的审批通道：客户端发一条请求，桌面端弹窗由人点，再把结论回传。
/// 桌面端没运行、超时、用户点拒绝，统一按拒绝处理——绝不放行。
/// </summary>
public static class ApprovalChannel
{
    /// <summary>审批通道命名管道的固定名称。</summary>
    public const string PipeName = "DataSurf.Approvals";

    /// <summary>等待人工审批的默认超时；超时按拒绝处理。</summary>
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromMinutes(5);

    /// <summary>请求审批；默认等 5 分钟，超时视为拒绝。</summary>
    public static async Task<ApprovalDecision> RequestAsync(
        ApprovalRequest request,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default)
    {
        var wait = timeout ?? DefaultTimeout;
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(wait);
            await using var client = new NamedPipeClientStream(".", PipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
            await client.ConnectAsync(cts.Token);

            var bytes = Encoding.UTF8.GetBytes(Serialize(request));
            await client.WriteAsync(bytes, cts.Token);
            await client.FlushAsync(cts.Token);

            var buffer = new byte[1024];
            var read = await client.ReadAsync(buffer, cts.Token);
            return read <= 0
                ? ApprovalDecision.Deny("界面没有回应审批请求")
                : ParseReply(Encoding.UTF8.GetString(buffer, 0, read));
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return ApprovalDecision.Deny("审批超时（" + (int)wait.TotalMinutes + " 分钟内无人处理），已按拒绝执行");
        }
        catch (IOException ex)
        {
            return ApprovalDecision.Deny("界面未运行，无法审批：" + ex.Message);
        }
    }

    /// <summary>把审批请求序列化为 JSON 文本，用于管道传输。</summary>
    /// <param name="request">待序列化的审批请求。</param>
    /// <returns>UTF-8 JSON 字符串。</returns>
    public static string Serialize(ApprovalRequest request)
    {
        using var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            writer.WriteString("Connection", request.Connection);
            writer.WriteString("Statement", request.Statement);
            writer.WriteString("Source", request.Source);
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.ToArray());
    }

    /// <summary>解析管道收到的请求文本；格式错误或缺语句时返回 false 并给出原因。</summary>
    /// <param name="text">收到的请求文本。</param>
    /// <param name="request">解析出的审批请求；失败时为占位空请求。</param>
    /// <param name="error">解析失败原因；成功时为空字符串。</param>
    /// <returns>解析成功返回 <see langword="true"/>。</returns>
    public static bool TryParse(string text, out ApprovalRequest request, out string error)
    {
        try
        {
            using var document = JsonDocument.Parse(text);
            var root = document.RootElement;
            request = new ApprovalRequest(
                Get(root, "Connection"),
                Get(root, "Statement"),
                Get(root, "Source", "agent"));
            if (request.Statement.Trim().Length == 0)
            {
                error = "审批缺少语句";
                return false;
            }

            error = string.Empty;
            return true;
        }
        catch (JsonException ex)
        {
            request = new ApprovalRequest(string.Empty, string.Empty, "agent");
            error = "审批请求格式错误：" + ex.Message;
            return false;
        }

        static string Get(JsonElement root, string name, string fallback = "") =>
            root.TryGetProperty(name, out var value) ? value.GetString() ?? fallback : fallback;
    }

    /// <summary>回复只有两种前缀，客户端按前缀判定，其余细节只用于说明。</summary>
    public static string FormatReply(ApprovalDecision decision) =>
        decision.Allowed ? "ALLOW " + decision.Reason : "DENY " + decision.Reason;

    /// <summary>解析管道回传的回复文本，按 ALLOW / DENY 前缀还原审批结论。</summary>
    /// <param name="text">收到的回复文本。</param>
    /// <returns>解析出的审批结论；无法识别时按拒绝处理。</returns>
    public static ApprovalDecision ParseReply(string text)
    {
        var trimmed = text.Trim();
        if (trimmed.StartsWith("ALLOW", StringComparison.Ordinal))
        {
            return ApprovalDecision.Allow(trimmed.Length > 6 ? trimmed[6..].Trim() : "已批准");
        }

        if (trimmed.StartsWith("DENY", StringComparison.Ordinal))
        {
            return ApprovalDecision.Deny(trimmed.Length > 5 ? trimmed[5..].Trim() : "已拒绝");
        }

        return ApprovalDecision.Deny("无法识别的审批回复：" + trimmed);
    }

    /// <summary>桌面端监听器：单连接串行，等人工点击期间不占界面线程。</summary>
    public sealed class Server : IAsyncDisposable
    {
        private readonly CancellationTokenSource _stop = new();
        private readonly Func<ApprovalRequest, Task<ApprovalDecision>> _handler;
        private Task? _loop;

        /// <summary>创建监听服务器，绑定审批处理委托。</summary>
        /// <param name="handler">收到请求后产出审批结论的委托。</param>
        public Server(Func<ApprovalRequest, Task<ApprovalDecision>> handler)
        {
            _handler = handler;
        }

        /// <summary>启动后台监听循环；重复调用不重复启动。</summary>
        public void Start() => _loop ??= Task.Run(() => LoopAsync(_stop.Token));

        private async Task LoopAsync(CancellationToken cancellationToken)
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                try
                {
                    await using var server = new NamedPipeServerStream(
                        PipeName,
                        PipeDirection.InOut,
                        1,
                        PipeTransmissionMode.Byte,
                        PipeOptions.Asynchronous);
                    await server.WaitForConnectionAsync(cancellationToken);

                    var buffer = new byte[64 * 1024];
                    var read = await server.ReadAsync(buffer, cancellationToken);
                    var text = Encoding.UTF8.GetString(buffer, 0, read);

                    string reply;
                    if (TryParse(text, out var request, out var error))
                    {
                        try
                        {
                            reply = FormatReply(await _handler(request));
                        }
                        catch (Exception ex)
                        {
                            reply = FormatReply(ApprovalDecision.Deny("界面处理审批失败：" + ex.Message));
                        }
                    }
                    else
                    {
                        reply = FormatReply(ApprovalDecision.Deny(error));
                    }

                    var bytes = Encoding.UTF8.GetBytes(reply);
                    await server.WriteAsync(bytes, cancellationToken);
                    await server.FlushAsync(cancellationToken);
                    Debug.WriteLine("approval handled");
                }
                catch (OperationCanceledException)
                {
                    return;
                }
                catch (IOException)
                {
                    // 客户端断开：等下一个
                }
            }
        }

        /// <summary>停止监听循环并释放取消令牌源。</summary>
        public async ValueTask DisposeAsync()
        {
            await _stop.CancelAsync();
            if (_loop is not null)
            {
                try
                {
                    await _loop;
                }
                catch (OperationCanceledException)
                {
                }
            }

            _stop.Dispose();
        }
    }
}
