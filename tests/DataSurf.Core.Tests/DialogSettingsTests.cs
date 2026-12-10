using DataSurf.Abstractions;
using DataSurf.Core.Connections;

namespace DataSurf.Core.Tests;

public sealed class DialogSettingsTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "datasurf-dlg2-" + Guid.NewGuid().ToString("N")[..8]);

    [Fact]
    public void NewDialogFieldsSurviveSaveAndReload()
    {
        var store = new ConnectionStore(_directory);
        var properties = new Dictionary<string, string> { ["lock_timeout"] = "5s" };
        store.Save(new SavedConnection(
            "c1",
            "探针",
            "postgres",
            "Host=localhost;Database=probe",
            AuthMethod: "kerberos",
            JdbcUrl: "jdbc:postgresql://localhost/probe",
            StartupScript: "set search_path to public",
            IntrospectionScope: "schema",
            IdleDisconnectSeconds: 300,
            TrustStore: "C:\\certs\\trust.jks",
            Properties: properties,
            VmOptions: "-Xmx512m"));

        var stored = Assert.Single(store.List());
        Assert.Equal("kerberos", stored.AuthMethod);
        Assert.Equal("jdbc:postgresql://localhost/probe", stored.JdbcUrl);
        Assert.Equal("set search_path to public", stored.StartupScript);
        Assert.Equal("schema", stored.IntrospectionScope);
        Assert.Equal(300, stored.IdleDisconnectSeconds);
        Assert.Equal("C:\\certs\\trust.jks", stored.TrustStore);
        Assert.Equal("5s", stored.Properties?["lock_timeout"]);
        Assert.Equal("-Xmx512m", stored.VmOptions);

        var profile = store.ToProfile("探针");
        Assert.Equal("kerberos", profile.AuthMethod);
        Assert.Equal("schema", profile.IntrospectionScope);
        Assert.Equal(300, profile.IdleDisconnectSeconds);
        Assert.Equal("5s", profile.Properties?["lock_timeout"]);
    }

    [Fact]
    public void SchemaPatternAndObjectFilter_SurviveSaveAndReload()
    {
        var store = new ConnectionStore(_directory);
        store.Save(new SavedConnection(
            "c-pattern",
            "模式筛选库",
            "postgres",
            "Host=localhost;Database=probe",
            SchemasPattern: "public,orders",
            ObjectFilter: "active"));

        var stored = Assert.Single(store.List());
        Assert.Equal("public,orders", stored.SchemasPattern);
        Assert.Equal("active", stored.ObjectFilter);

        var profile = store.ToProfile("模式筛选库");
        Assert.Equal("public,orders", profile.SchemasPattern);
        Assert.Equal("active", profile.ObjectFilter);
    }

    [Fact]
    public void CommentAndColorTag_SurviveSaveAndReload()
    {
        var store = new ConnectionStore(_directory);
        store.Save(new SavedConnection(
            "c-comment",
            "备注库",
            "postgres",
            "Host=localhost;Database=probe",
            Comment: "仅限只读分析",
            ColorTag: "蓝"));

        var stored = Assert.Single(store.List());
        Assert.Equal("仅限只读分析", stored.Comment);
        Assert.Equal("蓝", stored.ColorTag);

        var profile = store.ToProfile("备注库");
        Assert.Equal("仅限只读分析", profile.Comment);
        Assert.Equal("蓝", profile.ColorTag);
    }

    [Fact]
    public void LegacyEntryWithoutNewFieldsDefaultsToNull()
    {
        Directory.CreateDirectory(_directory);
        File.WriteAllText(
            Path.Combine(_directory, "connections.json"),
            """
            {"connections":[{"id":"c2","name":"旧库","provider":"sqlite","connectionString":"Data Source=x.db"}]}
            """);

        var stored = Assert.Single(new ConnectionStore(_directory).List());
        Assert.Null(stored.AuthMethod);
        Assert.Null(stored.JdbcUrl);
        Assert.Null(stored.StartupScript);
        Assert.Null(stored.IntrospectionScope);
        Assert.Null(stored.IdleDisconnectSeconds);
        Assert.Null(stored.TrustStore);
        Assert.Null(stored.Properties);
        Assert.Null(stored.VmOptions);
        Assert.Null(stored.Comment);
        Assert.Null(stored.ColorTag);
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
