using System.Diagnostics.CodeAnalysis;
using DataSurf.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Server;

namespace DataSurf.Agent;

/// <summary>
/// MCP 入口：stdio 传输，工具来自 McpTools。
/// stdio 上任何一行日志都会污染协议流，所以日志提供程序全部清空。
/// </summary>
public static class McpEntry
{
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
            .WithToolsFromAssembly();

        await builder.Build().RunAsync();
        return 0;
    }
}
