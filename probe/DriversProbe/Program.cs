using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Client;
using ModelContextProtocol.Server;
using Npgsql;

namespace DriversProbe;

internal static class Program
{
    private static async Task<int> Main(string[] args)
    {
        var mode = args.Length > 0 ? args[0] : "all";
        Console.Error.WriteLine($"mode={mode} runtime={Environment.Version}");

        return mode switch
        {
            "pg" => Pg(),
            "sqlite" => Sqlite(),
            "mcp-server" => await McpServerAsync(),
            "mcp-client" => await McpClientAsync(),
            _ => await AllAsync()
        };
    }

    private static async Task<int> AllAsync()
    {
        var code = Pg();
        if (code != 0) return code;
        code = Sqlite();
        if (code != 0) return code;
        return await McpClientAsync();
    }

    private static int Pg()
    {
        var conn = Environment.GetEnvironmentVariable("PG_CONN")
                   ?? "Host=127.0.0.1;Port=5432;Username=postgres;Password=postgres;Database=postgres";

        try
        {
            using var c = new NpgsqlConnection(conn);
            c.Open();

            using (var cmd = new NpgsqlCommand("select version()", c))
            {
                var v = (string?)cmd.ExecuteScalar() ?? "";
                Console.WriteLine("PG_VERSION=" + v.Split(',')[0]);
            }

            using (var cmd = new NpgsqlCommand("create temp table probe(id int primary key, name text, ok boolean)", c))
                cmd.ExecuteNonQuery();

            using (var cmd = new NpgsqlCommand("insert into probe(id,name,ok) values (@i,@n,@o)", c))
            {
                cmd.Parameters.AddWithValue("i", 1);
                cmd.Parameters.AddWithValue("n", "中文参数");
                cmd.Parameters.AddWithValue("o", true);
                cmd.ExecuteNonQuery();
            }

            using (var cmd = new NpgsqlCommand("select id,name,ok from probe where id=@i", c))
            {
                cmd.Parameters.AddWithValue("i", 1);
                using var r = cmd.ExecuteReader();
                if (!r.Read()) { Console.WriteLine("PG_FAIL=no rows"); return 11; }

                var id = r.GetInt32(0);
                var name = r.GetString(1);
                var ok = r.GetBoolean(2);
                if (id != 1 || name != "中文参数" || !ok) { Console.WriteLine("PG_FAIL=value mismatch"); return 12; }

                Console.WriteLine($"PG_ROW={id}/{name}/{ok}");
            }

            Console.WriteLine("PG_RESULT=ok");
            return 0;
        }
        catch (Exception ex)
        {
            Console.WriteLine("PG_FAIL=" + ex.GetType().FullName + " :: " + ex.Message);
            return 10;
        }
    }

    private static int Sqlite()
    {
        var path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "driversprobe.db");
        try
        {
            if (System.IO.File.Exists(path)) System.IO.File.Delete(path);

            using var c = new SqliteConnection($"Data Source={path}");
            c.Open();

            using (var cmd = c.CreateCommand())
            {
                cmd.CommandText = "create table probe(id integer primary key, name text, amount real)";
                cmd.ExecuteNonQuery();
            }

            using (var cmd = c.CreateCommand())
            {
                cmd.CommandText = "insert into probe(name,amount) values (@n,@a)";
                cmd.Parameters.AddWithValue("@n", "中文值");
                cmd.Parameters.AddWithValue("@a", 1.25);
                cmd.ExecuteNonQuery();
            }

            using (var cmd = c.CreateCommand())
            {
                cmd.CommandText = "select id,name,amount from probe";
                using var r = cmd.ExecuteReader();
                if (!r.Read()) { Console.WriteLine("SQLITE_FAIL=no rows"); return 21; }

                var name = r.GetString(1);
                var amount = r.GetDouble(2);
                if (name != "中文值" || Math.Abs(amount - 1.25) > 0.0001) { Console.WriteLine("SQLITE_FAIL=value mismatch"); return 22; }

                Console.WriteLine($"SQLITE_ROW={r.GetInt32(0)}/{name}/{amount}");
            }

            Console.WriteLine("SQLITE_VER=" + c.ServerVersion);
            Console.WriteLine("SQLITE_RESULT=ok");
            return 0;
        }
        catch (Exception ex)
        {
            Console.WriteLine("SQLITE_FAIL=" + ex.GetType().FullName + " :: " + ex.Message);
            return 20;
        }
    }

    [System.Diagnostics.CodeAnalysis.DynamicDependency(
        System.Diagnostics.CodeAnalysis.DynamicallyAccessedMemberTypes.PublicMethods, typeof(ProbeTools))]
    private static async Task<int> McpServerAsync()
    {
        var builder = Host.CreateApplicationBuilder(Array.Empty<string>());
        builder.Logging.ClearProviders();

        builder.Services
            .AddMcpServer()
            .WithStdioServerTransport()
            .WithToolsFromAssembly();

        await builder.Build().RunAsync();
        return 0;
    }

    private static async Task<int> McpClientAsync()
    {
        var self = Environment.ProcessPath;
        if (string.IsNullOrEmpty(self)) { Console.WriteLine("MCP_FAIL=no process path"); return 30; }

        try
        {
            var transport = new StdioClientTransport(new StdioClientTransportOptions
            {
                Name = "probe-client",
                Command = self,
                Arguments = new[] { "mcp-server" }
            });

            await using var client = await McpClient.CreateAsync(transport);

            var tools = await client.ListToolsAsync();
            Console.WriteLine("MCP_TOOLS=" + tools.Count);

            var hasEcho = false;
            foreach (var t in tools)
            {
                if (t.Name == "echo") hasEcho = true;
            }

            if (!hasEcho) { Console.WriteLine("MCP_FAIL=echo tool missing"); return 31; }

            var result = await client.CallToolAsync("echo", new Dictionary<string, object?> { ["text"] = "你好" });
            var text = result.Content.Count > 0 ? result.Content[0].ToString() : "";
            Console.WriteLine("MCP_CALL=" + text);

            Console.WriteLine("MCP_RESULT=ok");
            return 0;
        }
        catch (Exception ex)
        {
            Console.WriteLine("MCP_FAIL=" + ex.GetType().FullName + " :: " + ex.Message);
            return 32;
        }
    }
}

[McpServerToolType]
public static class ProbeTools
{
    [McpServerTool, Description("回显输入文本")]
    public static string Echo(string text) => "echo:" + text;
}
