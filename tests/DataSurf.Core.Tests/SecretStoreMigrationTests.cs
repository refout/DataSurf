using System.Text;
using DataSurf.Abstractions;
using DataSurf.Core.Connections;
using DataSurf.Core.Connections.Secrets;

namespace DataSurf.Core.Tests;

/// <summary>
/// 凭据存储迁移与降级回归：旧明文/旧 DPAPI 一次性迁移后落盘不留明文；
/// 平台安全存储不可用时不持久化明文，保存动作显式拒绝。
/// </summary>
public sealed class SecretStoreMigrationTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "datasurf-secret-mig-" + Guid.NewGuid().ToString("N")[..8]);

    public SecretStoreMigrationTests()
    {
        Directory.CreateDirectory(_directory);
    }

    [Fact]
    public void LegacyPlaintext_IsMigratedToSealed_AndPlaintextDisappears()
    {
        WriteLegacyConnection();
        var legacyValue = Convert.ToBase64String(Encoding.UTF8.GetBytes("legacy-pass-123"));
        File.WriteAllText(Path.Combine(_directory, "credentials.json"),
            $"{{\"c1:db\":{{\"protected\":false,\"value\":\"{legacyValue}\"}}}}");

        var store = new ConnectionStore(_directory);
        var profile = store.ToProfile("mig");

        var credentialsText = File.ReadAllText(Path.Combine(_directory, "credentials.json"));
        Assert.DoesNotContain("legacy-pass-123", credentialsText, StringComparison.Ordinal);
        Assert.Contains("\"scheme\": \"dpapi1\"", credentialsText, StringComparison.Ordinal);
        Assert.Contains("Password=legacy-pass-123", profile.ConnectionString, StringComparison.Ordinal);
    }

    [Fact]
    public void LegacyDpapiBlob_RoundTrips_OnWindows()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        WriteLegacyConnection();
        var cipher = Convert.ToBase64String(WindowsDpapiSecretStore.ProtectLegacy(Encoding.UTF8.GetBytes("old-dpapi-pass")));
        File.WriteAllText(Path.Combine(_directory, "credentials.json"),
            $"{{\"c1:db\":{{\"protected\":true,\"value\":\"{cipher}\"}}}}");

        var store = new ConnectionStore(_directory);
        var profile = store.ToProfile("mig");

        Assert.Contains("Password=old-dpapi-pass", profile.ConnectionString, StringComparison.Ordinal);
        var credentialsText = File.ReadAllText(Path.Combine(_directory, "credentials.json"));
        Assert.DoesNotContain("\"protected\"", credentialsText, StringComparison.Ordinal);
        Assert.Contains("\"scheme\": \"dpapi1\"", credentialsText, StringComparison.Ordinal);
    }

    [Fact]
    public void UnavailableStore_DoesNotPersistPlaintext_AndSaveRejects()
    {
        var store = new ConnectionStore(_directory, new UnavailableSecretStore("no-dbus-session"));

        Assert.Throws<ProviderException>(() => store.Save(
            new SavedConnection("c1", "u", "postgres", "Host=localhost;Database=x;Password=secret-xyz"),
            saveDatabasePassword: true));

        var credentialsPath = Path.Combine(_directory, "credentials.json");
        if (File.Exists(credentialsPath))
        {
            Assert.DoesNotContain("secret-xyz", File.ReadAllText(credentialsPath), StringComparison.Ordinal);
        }
    }

    [Fact]
    public void UnavailableStore_LeavesLegacyPlaintext_Untouched()
    {
        var legacyValue = Convert.ToBase64String(Encoding.UTF8.GetBytes("legacy-plain-456"));
        File.WriteAllText(Path.Combine(_directory, "credentials.json"),
            $"{{\"c1:db\":{{\"protected\":false,\"value\":\"{legacyValue}\"}}}}");

        var store = new ConnectionStore(_directory, new UnavailableSecretStore("no-dbus-session"));
        store.List();

        var credentialsText = File.ReadAllText(Path.Combine(_directory, "credentials.json"));
        Assert.Contains("\"protected\"", credentialsText, StringComparison.Ordinal);
        Assert.DoesNotContain("\"scheme\"", credentialsText, StringComparison.Ordinal);
    }

    private void WriteLegacyConnection()
    {
        File.WriteAllText(Path.Combine(_directory, "connections.json"),
            "{\"connections\":[{\"id\":\"c1\",\"name\":\"mig\",\"provider\":\"postgres\",\"connectionString\":\"Host=localhost;Database=x\"}]}");
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_directory, recursive: true);
        }
        catch (IOException)
        {
        }
    }
}
