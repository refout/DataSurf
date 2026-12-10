using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using StackExchange.Redis;

namespace RedisProbe;

/// <summary>
/// Redis 冒烟探针：连接、服务端信息、PING、SET/GET、SCAN 键浏览、发布订阅逐项取证，
/// 每项打印实际返回值；结论 RESULT=connected，不把“端口通”记成功能通过。
/// </summary>
internal static class Program
{
    private static int _pass;
    private static int _fail;

    private static async Task<int> Main()
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;

        var address = Environment.GetEnvironmentVariable("REDIS_ADDR") ?? "10.0.0.10:63791";
        var password = Environment.GetEnvironmentVariable("REDIS_PASSWORD");
        var expectServer = Environment.GetEnvironmentVariable("REDIS_EXPECT") == "1";

        Console.WriteLine($"runtime={Environment.Version} addr={address} expect={expectServer}");

        ConfigurationOptions options;
        try
        {
            options = ConfigurationOptions.Parse(address);
        }
        catch (Exception ex)
        {
            Console.WriteLine("CONFIG_FAIL=" + ex.GetType().FullName);
            return 2;
        }

        options.ConnectTimeout = 2000;
        options.AbortOnConnectFail = false;
        options.ConnectRetry = 1;
        if (!string.IsNullOrWhiteSpace(password))
        {
            options.Password = password;
        }

        var resp3 = Environment.GetEnvironmentVariable("REDIS_RESP3") == "1";
        if (resp3)
        {
            options.Protocol = RedisProtocol.Resp3;
        }

        var admin = Environment.GetEnvironmentVariable("REDIS_ADMIN") == "1";
        if (admin)
        {
            options.AllowAdmin = true;
        }
        Console.WriteLine("protocol=" + (resp3 ? "resp3" : "resp2") + " admin=" + admin);

        ConnectionMultiplexer mux;
        try
        {
            mux = await ConnectionMultiplexer.ConnectAsync(options);
        }
        catch (Exception ex)
        {
            Console.WriteLine("CONNECT_FAIL=" + ex.GetType().FullName);
            Console.WriteLine("MSG=" + ex.Message);
            return IsTrimFailure(ex) ? 3 : 4;
        }

        using (mux)
        {
            var db = mux.GetDatabase();
            var endpoint = mux.GetEndPoints()[0];
            var server = mux.GetServer(endpoint);

            await CheckAsync("connect", () => Task.FromResult(true), "multiplexer connected endpoint=" + endpoint);

            // 服务端信息（INFO 需 admin 模式，REDIS_ADMIN=1 时 AllowAdmin 开启）。
            try
            {
                var info = await server.InfoAsync("server");
                foreach (var group in info)
                foreach (var kv in group)
                {
                    if (kv.Key is "redis_version" or "redis_mode" or "os")
                    {
                        Console.WriteLine("SERVER_" + kv.Key.ToUpperInvariant() + "=" + kv.Value);
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("INFO_FAIL=" + ex.GetType().Name + " :: " + ex.Message);
            }

            // PING：原始命令回 PONG，另记驱动探活时延。
            var pong = (RedisValue)await db.ExecuteAsync("PING");
            var pingLatency = await db.PingAsync();
            Console.WriteLine("PING=" + pingLatency.TotalMilliseconds.ToString("F1") + "ms");
            await CheckAsync("ping", () => Task.FromResult(pong.ToString() == "PONG"), "raw PING=" + pong);

            // SET / GET 往返。
            await db.StringSetAsync("probe:key", "hello");
            var roundTrip = await db.StringGetAsync("probe:key");
            Console.WriteLine("SETGET=" + roundTrip);
            await CheckAsync("setget", () => Task.FromResult(roundTrip == "hello"), "SET probe:key=hello");

            // SCAN 键浏览。
            var keys = new List<string>();
            await foreach (var key in server.KeysAsync(pattern: "probe:*", pageSize: 250))
            {
                keys.Add(key.ToString());
            }

            var keyList = string.Join(",", keys.OrderBy(k => k, StringComparer.Ordinal));
            await CheckAsync("scan", () => Task.FromResult(keys.Count > 0), "scan probe:* keys=" + keys.Count + " [" + keyList + "]");

            // 订阅/发布（原有链路）。
            var channel = "probe:chan";
            var received = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            var sub = mux.GetSubscriber();
            await sub.SubscribeAsync(RedisChannel.Literal(channel), (_, value) => received.TrySetResult(value.ToString()));
            await sub.PublishAsync(RedisChannel.Literal(channel), "hello-pubsub");
            var done = await Task.WhenAny(received.Task, Task.Delay(3000)) == received.Task;
            if (done)
            {
                await sub.UnsubscribeAsync(RedisChannel.Literal(channel));
            }

            Console.WriteLine("PUBSUB=" + (done ? received.Task.Result : "timeout"));
            await CheckAsync("pubsub", () => Task.FromResult(done), "channel=" + channel);
        }

        if (_fail > 0)
        {
            Console.WriteLine("RESULT=failed fail=" + _fail);
            return 5;
        }

        Console.WriteLine("RESULT=connected");
        return 0;
    }

    private static async Task CheckAsync(string name, Func<Task<bool>> verify, string detail)
    {
        bool ok;
        try
        {
            ok = await verify();
        }
        catch (Exception ex)
        {
            ok = false;
            detail += " EX=" + ex.GetType().Name + ":" + ex.Message;
        }

        if (ok)
        {
            _pass++;
        }
        else
        {
            _fail++;
        }

        Console.WriteLine("PROBE " + name + (ok ? " PASS " : " FAIL ") + detail);
    }

    private static bool IsTrimFailure(Exception ex) =>
        ex is TypeInitializationException
        || ex is MissingMethodException
        || (ex.GetType().FullName?.Contains("MissingMember", StringComparison.Ordinal) ?? false);
}
