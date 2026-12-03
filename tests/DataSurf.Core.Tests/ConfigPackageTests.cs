using DataSurf.Abstractions;
using DataSurf.Core.Actions;
using DataSurf.Core.Config;
using Xunit;

namespace DataSurf.Core.Tests;

public sealed class ConfigPackageTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "ds-pack-" + Guid.NewGuid().ToString("N")[..8]);

    private SavedConnection Connection(string name) =>
        new("id-" + name, name, "postgres", "Host=db;Port=5432;Username=u;Database=d", "测试");

    [Fact]
    public void SignedPackageRoundTripsWithoutCredentials()
    {
        var path = Path.Combine(_folder, "pack.dspack");
        var payload = ConfigPackage.BuildPayload(
            [Connection("一"), Connection("二"), Connection("三")],
            [new CustomAction("a1", "查活跃", "注释", "connection", null, null, null, "select 1")]);
        ConfigPackage.Save(path, payload, "1.5.0", _folder);

        var raw = File.ReadAllText(path);
        Assert.DoesNotContain("Password", raw);

        var result = ConfigPackage.Read(path, "1.5.0", _folder);
        Assert.Equal(ConfigPackStatus.Ok, result.Status);
        Assert.Equal(3, result.Payload!.Connections.Count);
        Assert.Single(result.Payload.Actions);
    }

    [Fact]
    public void OneByteChangeBreaksSignature()
    {
        var path = Path.Combine(_folder, "pack.dspack");
        ConfigPackage.Save(path, ConfigPackage.BuildPayload([Connection("一")], []), "1.5.0", _folder);
        var text = File.ReadAllText(path);
        var index = text.IndexOf("payload=", StringComparison.Ordinal) + "payload=".Length + 12;
        var changed = text[..index] + (text[index] == 'A' ? 'B' : 'A') + text[(index + 1)..];
        File.WriteAllText(path, changed);

        var result = ConfigPackage.Read(path, "1.5.0", _folder);
        Assert.Equal(ConfigPackStatus.BadSignature, result.Status);
    }

    [Fact]
    public void UnsignedPackageIsAllowedButFlagged()
    {
        var path = Path.Combine(_folder, "plain.dspack");
        Directory.CreateDirectory(_folder);
        var payload = ConfigPackage.BuildPayload([Connection("一")], []);
        File.WriteAllText(path, string.Join(
            "\n",
            ConfigPackage.Magic,
            "app=1.5.0",
            "required=1.0.0",
            "payload=" + Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(payload)),
            string.Empty));

        var result = ConfigPackage.Read(path, "1.5.0", _folder);
        Assert.Equal(ConfigPackStatus.Unsigned, result.Status);
        Assert.Single(result.Payload!.Connections);
    }

    [Fact]
    public void NewerRequiredVersionIsRejected()
    {
        var path = Path.Combine(_folder, "newer.dspack");
        ConfigPackage.Save(path, ConfigPackage.BuildPayload([], []), "1.5.0", _folder, requiredVersion: "2.0.0");
        var result = ConfigPackage.Read(path, "1.5.0", _folder);
        Assert.Equal(ConfigPackStatus.RequiresNewer, result.Status);
        Assert.Contains("2.0.0", result.Message);
    }

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, true);
        }
    }
}
