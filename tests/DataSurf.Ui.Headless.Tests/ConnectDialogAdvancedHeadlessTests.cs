using System.Text.RegularExpressions;
using Avalonia.Controls;
using DataSurf.Abstractions;
using DataSurf.Core.Connections;
using DataSurf.Core.Connections.Metadata;
using DataSurf.Desktop.Connections.Dialog;
using DataSurf.Desktop.Connections.Wizard;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// 高级页无头回归：五库属性行非零、已设置项加粗口径、就地编辑改值回读、+/- 增删，
/// 以及界面文本不出现 Key=Value 形式的连接串拼接。
/// </summary>
public sealed class ConnectDialogAdvancedHeadlessTests
{
    private static readonly Regex Cjk = new("[㐀-䶿一-鿿]", RegexOptions.Compiled);

    private static ConnectDialog CreateDialog()
    {
        var providers = new[]
        {
            new ProviderDescriptor("postgres", "PostgreSQL", Capabilities.Metadata),
            new ProviderDescriptor("mysql", "MySQL", Capabilities.Metadata),
            new ProviderDescriptor("sqlserver", "SQL Server", Capabilities.Metadata),
            new ProviderDescriptor("sqlite", "SQLite", Capabilities.Metadata),
            new ProviderDescriptor("redis", "Redis", Capabilities.Metadata),
        };
        return new ConnectDialog(providers, "postgres");
    }

    private static int FindRowIndex(IReadOnlyList<(string Key, string Value, bool IsSet, bool IsUserDefined)> rows, string key)
    {
        for (var i = 0; i < rows.Count; i++)
        {
            if (rows[i].Key.Equals(key, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        return -1;
    }

    private static IEnumerable<Control> WalkControls(Control root)
    {
        yield return root;
        var children = root switch
        {
            Panel panel => panel.Children.OfType<Control>(),
            ContentControl content => content.Content is Control c ? new[] { c } : Array.Empty<Control>(),
            Decorator decorator => decorator.Child is Control c ? new[] { c } : Array.Empty<Control>(),
            _ => Array.Empty<Control>(),
        };
        foreach (var child in children)
        {
            foreach (var descendant in WalkControls(child))
            {
                yield return descendant;
            }
        }
    }

    [Fact]
    public async Task CatalogRows_Present_ForEachKnownProvider()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var dialog = CreateDialog();
                dialog.ShowPageForTest(4);
                var counts = new Dictionary<string, int>();
                foreach (var id in new[] { "postgres", "mysql", "sqlserver", "sqlite", "redis" })
                {
                    dialog.SelectProviderForTest(id);
                    counts[id] = dialog.AdvancedRowsForTest().Count;
                }

                return counts;
            },
            CancellationToken.None);

        Assert.All(report, pair => Assert.True(pair.Value > 0, $"{pair.Key} 属性行为空"));
    }

    [Fact]
    public async Task UserRow_IsSet_EditedValueRoundtrips_AndRemoveWorks()
    {
        var session = HeadlessFixture.Session;
        await session.Dispatch(
            () =>
            {
                var dialog = CreateDialog();
                dialog.ShowPageForTest(4);

                var catalogRows = dialog.AdvancedRowsForTest();
                Assert.All(catalogRows, row => Assert.False(row.IsSet));

                dialog.AddPropertyRowForTest("sample.key", "alpha");
                var added = dialog.AdvancedRowsForTest();
                var addedRow = added.Single(row => row.Key == "sample.key");
                Assert.True(addedRow.IsSet);
                Assert.True(addedRow.IsUserDefined);

                var index = added.ToList().FindIndex(row => row.Key == "sample.key");
                dialog.SetAdvancedValueForTest(index, "beta");
                var edited = dialog.AdvancedRowsForTest().Single(row => row.Key == "sample.key");
                Assert.Equal("beta", edited.Value);

                var properties = dialog.PropertiesForTest();
                Assert.Equal("beta", properties["sample.key"]);

                dialog.SelectAdvancedRowForTest(index);
                dialog.RemoveSelectedAdvancedRowForTest();
                Assert.DoesNotContain(dialog.AdvancedRowsForTest(), row => row.Key == "sample.key");
                return true;
            },
            CancellationToken.None);
    }

    [Fact]
    public async Task PrefilledProperty_IsSet_BoldByValue()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var providers = new[]
                {
                    new ProviderDescriptor("postgres", "PostgreSQL", Capabilities.Metadata),
                };
                var profile = new ConnectionProfile("postgres", "probe", "Host=localhost",
                    Properties: new Dictionary<string, string> { ["search_path"] = "public,audit" });
                var dialog = new ConnectDialog(providers, "postgres", last: profile);
                dialog.ShowPageForTest(4);

                var rows = dialog.AdvancedRowsForTest();
                var prefilled = rows.Single(row => row.Key == "search_path");
                return new { prefilled.IsSet, prefilled.Value, RowCount = rows.Count };
            },
            CancellationToken.None);

        Assert.True(report.IsSet);
        Assert.Equal("public,audit", report.Value);
        Assert.True(report.RowCount > 1);
    }

    [Fact]
    public async Task PageText_DoesNotContainKeyEqualsValueConcatenation()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var dialog = CreateDialog();
                dialog.ShowPageForTest(4);
                return WalkControls(dialog.PageHostForTest(4))
                    .SelectMany(control => control switch
                    {
                        TextBlock block => new[] { block.Text ?? string.Empty },
                        TextBox box => new[] { box.Text ?? string.Empty, box.PlaceholderText ?? string.Empty },
                        _ => Array.Empty<string>(),
                    })
                    .Where(text => text.Length > 0)
                    .ToArray();
            },
            CancellationToken.None);

        var concatenated = report.Where(text => Regex.IsMatch(text, @"\w\s*=\s*\w")).ToArray();
        Assert.Empty(concatenated);
    }

    [Fact]
    public async Task Postgres_SslMode_DescriptionMatchesDriverMetadata()
    {
        var session = HeadlessFixture.Session;
        var description = await session.Dispatch(
            () =>
            {
                var dialog = CreateDialog();
                dialog.ShowPageForTest(4);
                dialog.SelectProviderForTest("postgres");
                var rows = dialog.AdvancedRowsForTest();
                Assert.True(FindRowIndex(rows, "Ssl Mode") >= 0, "未找到 Ssl Mode 属性行");
                dialog.SelectAdvancedRowForTest("Ssl Mode");
                return dialog.AdvancedDescriptionForTest;
            },
            CancellationToken.None);

        Assert.True(ConnectionMetadataCatalog.Default.TryGetDescription("postgres", "SSL Mode", out var expected));
        Assert.Equal(expected, description);
    }

    [Fact]
    public async Task Sqlite_Cache_DescriptionMatchesManualSupplement()
    {
        var session = HeadlessFixture.Session;
        var description = await session.Dispatch(
            () =>
            {
                var dialog = CreateDialog();
                dialog.ShowPageForTest(4);
                dialog.SelectProviderForTest("sqlite");
                var rows = dialog.AdvancedRowsForTest();
                Assert.True(FindRowIndex(rows, "Cache") >= 0, "未找到 Cache 属性行");
                dialog.SelectAdvancedRowForTest("Cache");
                return dialog.AdvancedDescriptionForTest;
            },
            CancellationToken.None);

        Assert.True(ConnectionMetadataCatalog.Default.TryGetDescription("sqlite", "Cache", out var expected));
        Assert.Equal(expected, description);
    }

    [Fact]
    public async Task SqlServer_PacketSize_DescriptionIsEnglish()
    {
        var session = HeadlessFixture.Session;
        var description = await session.Dispatch(
            () =>
            {
                var dialog = CreateDialog();
                dialog.ShowPageForTest(4);
                dialog.SelectProviderForTest("sqlserver");
                var rows = dialog.AdvancedRowsForTest();
                Assert.True(FindRowIndex(rows, "Packet Size") >= 0, "未找到 Packet Size 属性行");
                dialog.SelectAdvancedRowForTest("Packet Size");
                return dialog.AdvancedDescriptionForTest;
            },
            CancellationToken.None);

        Assert.False(string.IsNullOrWhiteSpace(description));
        Assert.DoesNotMatch(Cjk, description);
    }

    [Fact]
    public async Task Properties_SurviveStoreSaveReload_AndReopenDialog()
    {
        var session = HeadlessFixture.Session;
        var folder = Path.Combine(Path.GetTempPath(), "ds-adv-rt-" + Guid.NewGuid().ToString("N")[..8]);
        var report = await session.Dispatch(
            () =>
            {
                var dialog = CreateDialog();
                dialog.ShowPageForTest(4);
                dialog.AddPropertyRowForTest("application_name", "datasurf-probe");
                dialog.AddPropertyRowForTest("max_auto_prepare", "20");

                var profile = dialog.ProfileForTest();
                Assert.NotNull(profile);

                var saved = DataSourceWizardPersistence.ToSaved(profile!, "c-adv-rt");
                var store = new ConnectionStore(folder);
                // 无头 CI 跑在 Linux 且无 D-Bus 会话，凭据库不可用；本用例只验证属性键值落盘往返，
                // 因此显式关闭密码持久化，避免触发 secret store。
                store.Save(saved, saveDatabasePassword: false);

                var reloaded = store.ToProfile("c-adv-rt");
                var reopened = new ConnectDialog(
                    new[] { new ProviderDescriptor("postgres", "PostgreSQL", Capabilities.Metadata) },
                    "postgres",
                    last: reloaded);
                reopened.ShowPageForTest(4);

                return new
                {
                    Stored = profile!.Properties,
                    Reopened = reopened.AdvancedRowsForTest(),
                    Json = File.ReadAllText(Path.Combine(folder, "connections.json")),
                };
            },
            CancellationToken.None);

        try
        {
            Assert.NotNull(report.Stored);
            Assert.Equal("datasurf-probe", report.Stored!["application_name"]);
            Assert.Equal("20", report.Stored!["max_auto_prepare"]);
            Assert.Contains(report.Reopened, row => row.Key == "application_name" && row.Value == "datasurf-probe");
            Assert.Contains(report.Reopened, row => row.Key == "max_auto_prepare" && row.Value == "20");
            Assert.Contains("\"properties\"", report.Json);
            Assert.Contains("\"application_name\": \"datasurf-probe\"", report.Json);
        }
        finally
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, true);
            }
        }
    }

    [Fact]
    public async Task Cancel_LeavesDraftProperties_Unpolluted()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var seed = new ConnectionProfile(
                    "postgres",
                    "探针库",
                    "Host=localhost;Database=probe",
                    Properties: new Dictionary<string, string> { ["search_path"] = "public" });
                var dialog = new ConnectDialog(
                    new[] { new ProviderDescriptor("postgres", "PostgreSQL", Capabilities.Metadata) },
                    "postgres",
                    last: seed);
                dialog.ShowPageForTest(4);

                // 只改控件，不点 Apply/OK：草稿 Profile 不应被新增/编辑属性污染。
                dialog.AddPropertyRowForTest("dirty.key", "dirty-value");

                var draft = dialog.SelectedDraftForTest!;
                return new { DraftProperties = draft.Profile.Properties };
            },
            CancellationToken.None);

        Assert.NotNull(report.DraftProperties);
        Assert.Equal("public", report.DraftProperties!["search_path"]);
        Assert.DoesNotContain(report.DraftProperties!, pair => pair.Key == "dirty.key");
    }

    [Fact]
    public async Task DuplicatePropertyKeys_AreRejected_OnBuildProfile()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var dialog = CreateDialog();
                dialog.ShowPageForTest(4);
                dialog.AddPropertyRowForTest("custom.probe.key", "first");
                dialog.AddPropertyRowForTest("Custom.Probe.Key", "second");

                var profile = dialog.ProfileForTest();
                return new
                {
                    Profile = profile,
                    Error = dialog.ErrorTextForTest,
                    Duplicates = dialog.DuplicatePropertyKeysForTest(),
                };
            },
            CancellationToken.None);

        Assert.Null(report.Profile);
        Assert.NotEmpty(report.Duplicates);
        Assert.Contains("custom.probe.key", report.Error, StringComparison.OrdinalIgnoreCase);
    }
}
