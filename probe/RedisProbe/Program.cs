using System;
using System.Threading.Tasks;
using StackExchange.Redis;

namespace RedisProbe;

internal static class Program
{
    private static async Task<int> Main()
    {
        var address = Environment.GetEnvironmentVariable("REDIS_ADDR") ?? "127.0.0.1:6379";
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

        var resp3 = Environment.GetEnvironmentVariable("REDIS_RESP3") == "1";
        if (resp3) options.Protocol = RedisProtocol.Resp3;
        var admin = Environment.GetEnvironmentVariable("REDIS_ADMIN") == "1";
        if (admin) options.AllowAdmin = true;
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
            try
            {
                var db = mux.GetDatabase();
                var pong = await db.PingAsync();
                Console.WriteLine("PING=" + pong.TotalMilliseconds.ToString("F1") + "ms");

                try
                {
                    var server = mux.GetServer(mux.GetEndPoints()[0]);
                    var info = await server.InfoAsync("server");
                    foreach (var group in info)
                    foreach (var kv in group)
                    {
                        if (kv.Key is "redis_version" or "redis_mode" or "os")
                            Console.WriteLine("SERVER_" + kv.Key.ToUpperInvariant() + "=" + kv.Value);
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine("INFO_FAIL=" + ex.GetType().Name + " :: " + ex.Message);
                }

                await db.StringSetAsync("probe:key", "hello");
                var roundTrip = await db.StringGetAsync("probe:key");
                Console.WriteLine("SETGET=" + roundTrip);

                var channel = "probe:chan";
                var received = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
                var sub = mux.GetSubscriber();
                await sub.SubscribeAsync(RedisChannel.Literal(channel), (_, value) => received.TrySetResult(value.ToString()));
                await sub.PublishAsync(RedisChannel.Literal(channel), "hello-pubsub");
                var done = await Task.WhenAny(received.Task, Task.Delay(3000)) == received.Task;
                if (done) await sub.UnsubscribeAsync(RedisChannel.Literal(channel));

                Console.WriteLine("PUBSUB=" + (done ? received.Task.Result : "timeout"));
                Console.WriteLine("RESULT=connected");
                return done && roundTrip == "hello" ? 0 : 5;
            }
            catch (Exception ex)
            {
                Console.WriteLine("RUNTIME_FAIL=" + ex.GetType().FullName);
                Console.WriteLine("MSG=" + ex.Message);
                return IsTrimFailure(ex) ? 3 : 6;
            }
        }
    }

    private static bool IsTrimFailure(Exception ex) =>
        ex is TypeInitializationException
        || ex is MissingMethodException
        || (ex.GetType().FullName?.Contains("MissingMember", StringComparison.Ordinal) ?? false);
}
