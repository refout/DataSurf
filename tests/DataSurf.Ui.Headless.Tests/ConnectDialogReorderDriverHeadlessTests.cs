using DataSurf.Abstractions;
using DataSurf.Core.Connections;
using DataSurf.Desktop.Connections.Dialog;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// #62 无头回归：连接列表拖拽排序落盘并重开保持、拖拽不影响选中连接、
/// 驱动信息行按当前 provider 显示真实程序集元数据（取不到回落「未知」）。
/// </summary>
public sealed class ConnectDialogReorderDriverHeadlessTests
{
    private const double DialogWidth = 996;
    private const double DialogHeight = 639;

    private static ProviderDescriptor[] Providers =>
        new[] { new ProviderDescriptor("postgres", "PostgreSQL", Capabilities.Metadata) };

    private static ConnectDialog CreateDialogWithDrafts(params ConnectionProfile[] profiles) =>
        new(Providers, "postgres", profiles.Length > 0 ? profiles[0] : null, null, null, null, null, null, true, null, null, null, profiles, null);

    private static void Arrange(ConnectDialog dialog)
    {
        dialog.InvalidateMeasure();
        dialog.InvalidateArrange();
        dialog.Measure(new Avalonia.Size(DialogWidth, DialogHeight));
        dialog.Arrange(new Avalonia.Rect(0, 0, DialogWidth, DialogHeight));
    }

    private static ConnectionProfile[] SampleProfiles() =>
        new[]
        {
            new ConnectionProfile("postgres", "Alpha", "Host=localhost;Database=alpha"),
            new ConnectionProfile("postgres", "Bravo", "Host=localhost;Database=bravo"),
            new ConnectionProfile("postgres", "Charlie", "Host=localhost;Database=charlie"),
        };

    [Fact]
    public async Task Reorder_PersistsOrder_AndSurvivesReopen()
    {
        var session = HeadlessFixture.Session;
        var folder = Path.Combine(Path.GetTempPath(), "ds-reorder-" + Guid.NewGuid().ToString("N")[..8]);
        var report = await session.Dispatch(
            () =>
            {
                var dialog = CreateDialogWithDrafts(SampleProfiles());
                dialog.Show();
                Arrange(dialog);

                var initialOrder = dialog.DraftOrderForTest().ToArray();
                var alphaId = dialog.DraftIdForTest("Alpha");
                var charlieId = dialog.DraftIdForTest("Charlie");
                Assert.NotNull(alphaId);
                Assert.NotNull(charlieId);

                dialog.ReorderDraftForTest(alphaId!, charlieId!);
                var reorderedOrder = dialog.DraftOrderForTest().ToArray();
                Assert.NotEqual(initialOrder, reorderedOrder);

                var selectedAfterReorder = dialog.SelectedDraftNameForTest;

                var store = new ConnectionStore(folder);
                for (var index = 0; index < reorderedOrder.Length; index++)
                {
                    var saved = new SavedConnection(
                        "c-reorder-" + index,
                        reorderedOrder[index],
                        "postgres",
                        "Host=localhost;Database=x",
                        DisplayOrder: index);
                    store.Save(saved, saveDatabasePassword: false);
                }

                var reopenedProfiles = store.List().Select(entry => store.ToProfile(entry.Name)).ToArray();
                var reopened = CreateDialogWithDrafts(reopenedProfiles);
                var reopenedOrder = reopened.DraftOrderForTest().ToArray();

                return new
                {
                    Reordered = reorderedOrder,
                    reopenedOrder,
                    selectedAfterReorder,
                    Json = File.ReadAllText(Path.Combine(folder, "connections.json")),
                };
            },
            CancellationToken.None);

        Assert.Equal(report.Reordered, report.reopenedOrder);
        Assert.Equal("Alpha", report.selectedAfterReorder);
        Assert.Contains("\"displayOrder\": 0", report.Json);
        Assert.Contains("\"displayOrder\": 1", report.Json);
        Assert.Contains("\"displayOrder\": 2", report.Json);
    }

    [Fact]
    public async Task Reorder_KeepsSelectedDraft_Unchanged()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var dialog = CreateDialogWithDrafts(SampleProfiles());
                dialog.Show();
                Arrange(dialog);

                var selectedBefore = dialog.SelectedDraftNameForTest;
                var bravoId = dialog.DraftIdForTest("Bravo");
                var charlieId = dialog.DraftIdForTest("Charlie");
                dialog.ReorderDraftForTest(bravoId!, charlieId!);

                return new { selectedBefore, selectedAfter = dialog.SelectedDraftNameForTest };
            },
            CancellationToken.None);

        Assert.Equal(report.selectedBefore, report.selectedAfter);
    }

    [Fact]
    public async Task DriverInfo_ShowsRealProviderMetadata_UnknownFallsBack()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var dialog = CreateDialogWithDrafts(SampleProfiles());
                dialog.Show();
                Arrange(dialog);

                var info = dialog.DriverInfoForTest;
                var fullRow = dialog.DriverFullRowForTest;

                var unknown = DriverInfo.Resolve("oracle");
                var unknownRow = DriverInfo.DescribeFull("oracle");

                return new
                {
                    info.DriverName,
                    info.Version,
                    info.AssemblyFile,
                    info.BuiltIn,
                    fullRow,
                    UnknownVersion = unknown.Version,
                    UnknownAssemblyFile = unknown.AssemblyFile,
                    unknownRow,
                    UnknownLabel = DataSurf.Desktop.Localization.Ui.T("Connect Dialog Driver Unknown"),
                };
            },
            CancellationToken.None);

        Assert.Equal("PostgreSQL", report.DriverName);
        if (report.Version is not null)
        {
            Assert.Matches("^\\d+\\.\\d+$", report.Version);
        }

        if (report.AssemblyFile is not null)
        {
            Assert.NotEmpty(report.AssemblyFile);
        }

        Assert.Contains("PostgreSQL", report.fullRow);
        Assert.Null(report.UnknownVersion);
        Assert.Null(report.UnknownAssemblyFile);
        Assert.Contains(report.UnknownLabel, report.unknownRow);
    }
}
