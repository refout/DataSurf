using System.IO.Pipes;
using System.Text;

namespace DataSurf.Workspace;

/// <summary>意图的三种形态；界面只认这三种，其余一律拒绝。</summary>
public static class IntentKinds
{
    /// <summary>草稿意图：把文本落到待编辑区。</summary>
    public const string Draft = "draft";

    /// <summary>聚焦意图：把焦点切到对应对象。</summary>
    public const string Focus = "focus";

    /// <summary>提示意图：在界面上给出一条提示。</summary>
    public const string Tip = "tip";

    /// <summary>判断给定意图类型是否属于已知的三种形态。</summary>
    /// <param name="kind">待判断的类型字符串。</param>
    /// <returns>命中已知类型返回 <see langword="true"/>。</returns>
    public static bool IsKnown(string kind) =>
        kind is Draft or Focus or Tip;
}

/// <summary>
/// 桌面端与 CLI/MCP 之间的意图通道：本机命名管道，一问一答。
/// 界面没起来时客户端立刻拿到原因，不会静默成功。
/// </summary>
public static class IntentChannel
{
    /// <summary>意图通道命名管道的固定名称。</summary>
    public const string PipeName = "DataSurf.Intents";

    private const int ConnectTimeoutMs = 800;

    /// <summary>发一条意图；返回 "OK" 或失败原因。</summary>
    public static async Task<string> PublishAsync(AgentIntent intent, CancellationToken cancellationToken = default)
    {
        if (!IntentKinds.IsKnown(intent.Kind))
        {
            return "未知意图类型：" + intent.Kind;
        }

        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(ConnectTimeoutMs);
            await using var client = new NamedPipeClientStream(".", PipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
            await client.ConnectAsync(timeout.Token);

            var message = Serialize(intent);
            var bytes = Encoding.UTF8.GetBytes(message);
            await client.WriteAsync(bytes, timeout.Token);
            await client.FlushAsync(timeout.Token);

            var buffer = new byte[512];
            var read = await client.ReadAsync(buffer, timeout.Token);
            return read <= 0 ? "界面没有回应" : Encoding.UTF8.GetString(buffer, 0, read);
        }
        catch (OperationCanceledException)
        {
            return "界面未运行（意图通道连接超时）";
        }
        catch (IOException ex)
        {
            return "界面未运行：" + ex.Message;
        }
    }

    /// <summary>意图序列化成一行 JSON；用 writer 手写，不依赖反射序列化（AOT 下被禁）。</summary>
    public static string Serialize(AgentIntent intent)
    {
        using var buffer = new MemoryStream();
        using (var writer = new System.Text.Json.Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            writer.WriteString("Kind", intent.Kind);
            writer.WriteString("Payload", intent.Payload);
            writer.WriteString("Source", intent.Source);
            writer.WriteBoolean("RequiresConfirmation", intent.RequiresConfirmation);
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.ToArray());
    }

    /// <summary>拼一个载荷对象；只支持字符串字段，够界面用。</summary>
    public static string Payload(params (string Key, string Value)[] fields)
    {
        using var buffer = new MemoryStream();
        using (var writer = new System.Text.Json.Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            foreach (var (key, value) in fields)
            {
                writer.WriteString(key, value);
            }

            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.ToArray());
    }

    /// <summary>解析管道收到的意图文本；缺 kind、类型未知或格式错误时返回 false 并给出原因。</summary>
    /// <param name="text">收到的意图文本。</param>
    /// <param name="intent">解析出的意图；失败时为占位空意图。</param>
    /// <param name="error">解析失败原因；成功时为空字符串。</param>
    /// <returns>解析成功返回 <see langword="true"/>。</returns>
    public static bool TryParse(string text, out AgentIntent intent, out string error)
    {
        try
        {
            using var document = System.Text.Json.JsonDocument.Parse(text);
            var root = document.RootElement;
            var kind = root.TryGetProperty("Kind", out var kindValue) ? kindValue.GetString() ?? string.Empty : string.Empty;
            var payload = root.TryGetProperty("Payload", out var payloadValue) ? payloadValue.GetString() ?? "{}" : "{}";
            var source = root.TryGetProperty("Source", out var sourceValue) ? sourceValue.GetString() ?? "agent" : "agent";
            var requiresConfirmation = root.TryGetProperty("RequiresConfirmation", out var confirmValue)
                                        && confirmValue.ValueKind == System.Text.Json.JsonValueKind.True;

            intent = new AgentIntent(kind, payload, source, requiresConfirmation);
            if (string.IsNullOrWhiteSpace(kind))
            {
                error = "意图缺少 kind";
                return false;
            }

            if (!IntentKinds.IsKnown(kind))
            {
                error = "未知意图类型：" + kind;
                return false;
            }

            error = string.Empty;
            return true;
        }
        catch (System.Text.Json.JsonException ex)
        {
            intent = new AgentIntent(string.Empty, string.Empty);
            error = "意图格式错误：" + ex.Message;
            return false;
        }
    }

    /// <summary>桌面端监听器：同一时刻只服务一个客户端，够用且不会抢界面线程。</summary>
    public sealed class Server : IAsyncDisposable
    {
        private readonly CancellationTokenSource _stop = new();
        private readonly Func<AgentIntent, Task<string>> _handler;
        private Task? _loop;

        /// <summary>创建监听服务器，绑定意图处理委托。</summary>
        /// <param name="handler">收到意图后产出回复的委托。</param>
        public Server(Func<AgentIntent, Task<string>> handler)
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
                    if (TryParse(text, out var intent, out var error))
                    {
                        try
                        {
                            reply = await _handler(intent);
                        }
                        catch (Exception ex)
                        {
                            reply = "ERR 界面处理失败：" + ex.GetType().Name + ": " + ex.Message;
                        }
                    }
                    else
                    {
                        reply = "ERR " + error;
                    }

                    var bytes = Encoding.UTF8.GetBytes(reply);
                    await server.WriteAsync(bytes, cancellationToken);
                    await server.FlushAsync(cancellationToken);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
                catch (IOException)
                {
                    // 客户端提前断开：继续等服务下一个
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
