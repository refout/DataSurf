using System;
using System.IO;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Npgsql;
using Renci.SshNet;

namespace SshProbe;

internal static class Program
{
    private static int _failed;

    private static string Env(string key, string fallback) =>
        Environment.GetEnvironmentVariable(key) ?? fallback;

    private static async Task<int> Main()
    {
        var host = Env("SSH_HOST", "127.0.0.1");
        var port = int.Parse(Env("SSH_PORT", "2222"));
        var user = Env("SSH_USER", "probe");
        var password = Env("SSH_PASSWORD", "probepass");
        var keyPath = Environment.GetEnvironmentVariable("SSH_KEY");
        var targetHost = Env("TARGET_HOST", "127.0.0.1");
        var targetPort = uint.Parse(Env("TARGET_PORT", "5432"));
        var expectFingerprint = Environment.GetEnvironmentVariable("EXPECT_FP");

        Console.WriteLine($"ssh={host}:{port} user={user} target={targetHost}:{targetPort}");

        try
        {
            // 1. 密码认证 + 本地端口转发 + 通过隧道查数据库
            var passwordInfo = new PasswordConnectionInfo(host, port, user, password)
            {
                Timeout = TimeSpan.FromSeconds(20)
            };

            using var client = new SshClient(passwordInfo);
            string? serverFingerprint = null;
            client.HostKeyReceived += (_, e) => serverFingerprint = Fingerprint(e.HostKey);
            client.Connect();
            _failed += Assert("password_auth", client.IsConnected, client.IsConnected ? "connected" : "not connected");
            Console.WriteLine("HOSTKEY=" + (serverFingerprint ?? "null"));

            using var tunnel = new ForwardedPortLocal("127.0.0.1", 0u, targetHost, targetPort);
            client.AddForwardedPort(tunnel);
            tunnel.Start();

            var boundPort = (int)tunnel.BoundPort;
            _failed += Assert("tunnel_started", tunnel.IsStarted, "port=" + boundPort);

            var connString =
                $"Host=127.0.0.1;Port={boundPort};Username=postgres;Password={Env("PG_PASSWORD", "postgres")};" +
                $"Database={Env("PG_DB", "probe")};Timeout=20;Pooling=false";

            await using (var conn = new NpgsqlConnection(connString))
            {
                await conn.OpenAsync();
                await using var cmd = new NpgsqlCommand("select 1 as one, current_database()::text as db", conn);
                await using var reader = await cmd.ExecuteReaderAsync();
                await reader.ReadAsync();
                var one = reader.GetInt32(0);
                var db = reader.GetString(1);
                Console.WriteLine($"TUNNEL_PG={one}/{db}");
                _failed += Assert("tunnel_pg", one == 1 && db.Length > 0, one + "/" + db);
            }

            tunnel.Stop();
            client.RemoveForwardedPort(tunnel);
            await Task.Delay(300);
            var closed = !CanConnect("127.0.0.1", boundPort);
            _failed += Assert("port_released", closed, closed ? "released" : "still listening");

            // 2. 密钥认证
            if (!string.IsNullOrWhiteSpace(keyPath) && File.Exists(keyPath))
            {
                using var keyFile = new PrivateKeyFile(keyPath);
                var keyInfo = new PrivateKeyConnectionInfo(host, port, user, keyFile)
                {
                    Timeout = TimeSpan.FromSeconds(20)
                };

                using var keyClient = new SshClient(keyInfo);
                keyClient.Connect();
                var result = keyClient.RunCommand("echo KEY_OK");
                var text = result.Result.Trim();
                _failed += Assert("key_auth", keyClient.IsConnected && text == "KEY_OK", "out=" + text);
            }
            else
            {
                Console.WriteLine("SKIP key_auth (SSH_KEY 未设置)");
            }

            // 3. host key 与预期不符时必须拒绝
            if (!string.IsNullOrWhiteSpace(expectFingerprint))
            {
                using var pinned = new SshClient(new PasswordConnectionInfo(host, port, user, password)
                {
                    Timeout = TimeSpan.FromSeconds(20)
                });

                pinned.HostKeyReceived += (_, e) =>
                    e.CanTrust = string.Equals(Fingerprint(e.HostKey), expectFingerprint, StringComparison.Ordinal);

                var rejected = false;
                try
                {
                    pinned.Connect();
                }
                catch (Exception ex)
                {
                    rejected = true;
                    Console.WriteLine("HOSTKEY_REJECT=" + ex.GetType().Name);
                }

                _failed += Assert("hostkey_reject", rejected, rejected ? "rejected" : "accepted wrong key");
            }
            else
            {
                Console.WriteLine("SKIP hostkey_reject (EXPECT_FP 未设置)");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine("FATAL=" + ex.GetType().FullName + " :: " + ex.Message);
            _failed++;
        }

        Console.WriteLine(_failed == 0 ? "SELFTEST=PASS" : "SELFTEST=FAIL failed=" + _failed);
        return _failed == 0 ? 0 : 1;
    }

    private static string Fingerprint(byte[] key)
    {
        var hash = SHA256.HashData(key);
        return "SHA256:" + Convert.ToBase64String(hash).TrimEnd('=');
    }

    private static bool CanConnect(string host, int port)
    {
        try
        {
            using var probe = new TcpClient();
            return probe.ConnectAsync(host, port).Wait(TimeSpan.FromMilliseconds(800)) && probe.Connected;
        }
        catch
        {
            return false;
        }
    }

    private static int Assert(string name, bool ok, string detail)
    {
        Console.WriteLine((ok ? "PASS " : "FAIL ") + name + " (" + detail + ")");
        return ok ? 0 : 1;
    }
}
