using System.Diagnostics.CodeAnalysis;
using DataSurf.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace DataSurf.Agent;

/// <summary>
/// MCP 入口：stdio 传输，工具来自 McpTools。
/// stdio 上任何一行日志都会污染协议流，所以日志提供程序全部清空。
/// </summary>
public static class McpEntry
{
    /// <summary>以 stdio 传输启动 MCP 服务，注册 McpTools 工具并阻塞运行到停止。</summary>
    /// <param name="factories">可用的 provider 工厂清单。</param>
    /// <returns>进程退出码，正常结束为 0。</returns>
    [DynamicDependency(DynamicallyAccessedMemberTypes.PublicMethods, typeof(McpTools))]
    public static async Task<int> RunAsync(IReadOnlyList<IProviderFactory> factories)
    {
        await using var broker = new SessionBroker(factories);
        McpTools.Broker = broker;

        var builder = Host.CreateApplicationBuilder(Array.Empty<string>());
        builder.Logging.ClearProviders();

        builder.Services
            .AddMcpServer()
            .WithStdioServerTransport()
            // 用泛型重载：非泛型的 WithToolsFromAssembly 会反射扫程序集，
            // AOT 分析器直接判 IL2026，且裁剪后可能扫不到工具
            .WithTools<McpTools>();

        await builder.Build().RunAsync();
        return 0;
    }
}
