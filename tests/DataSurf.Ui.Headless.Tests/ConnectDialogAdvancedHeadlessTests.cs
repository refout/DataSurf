using System.Text.RegularExpressions;
using Avalonia.Controls;
using DataSurf.Abstractions;
using DataSurf.Core.Connections.Metadata;
using DataSurf.Desktop.Connections.Dialog;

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
}
