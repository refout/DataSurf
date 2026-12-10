using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using DataSurf.Abstractions;
using DataSurf.Core.Localization;
using DataSurf.Desktop.Connections.Dialog;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// 架构页无头回归：无下拉、箭头与勾选互不触发、批量节点三态联动、默认库标注加粗、
/// 底部字段默认值与展开按钮、隐藏集合只含叶子且不被批量节点污染。
/// </summary>
public sealed class ConnectDialogSchemasHeadlessTests
{
    private const string DefaultDb = "datasurf_probe";

    private static ConnectDialog CreateDialog(
        IReadOnlyList<string>? schemas = null,
        IReadOnlyList<string>? hidden = null,
        IReadOnlyList<string>? databases = null,
        string? currentDatabase = null,
        Func<string, Task<IReadOnlyList<string>>>? loader = null)
    {
        var providers = new[]
        {
            new ProviderDescriptor("postgres", "PostgreSQL", Capabilities.Metadata),
        };
        return new ConnectDialog(
            providers,
            "postgres",
            last: null,
            existingNames: null,
            title: "headless",
            submitText: "保存",
            schemas,
            hidden,
            savePassword: true,
            databases,
            currentDatabase,
            loader);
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
    public async Task SchemasPage_DoesNotContainComboBox()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var dialog = CreateDialog(
                    schemas: new[] { "public", "orders", "logs" },
                    databases: new[] { DefaultDb },
                    currentDatabase: DefaultDb);
                var page = dialog.SchemasPageForTest;
                var comboBoxes = WalkControls(page).OfType<ComboBox>().ToArray();
                return new { comboBoxes.Length };
            },
            CancellationToken.None);

        Assert.Equal(0, report.Length);
    }

    [Fact]
    public async Task ArrowToggle_DoesNotChangeCheck_AndCheckToggle_DoesNotChangeExpansion()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var dialog = CreateDialog(
                    schemas: new[] { "public", "orders", "logs" },
                    databases: new[] { DefaultDb },
                    currentDatabase: DefaultDb);
                var otherKey = "db:" + DefaultDb + ":other";

                var arrow = dialog.SchemaArrowControlForTest(otherKey);
                var check = dialog.SchemaCheckControlForTest(otherKey);
                Assert.NotNull(arrow);
                Assert.NotNull(check);

                var before = dialog.SchemaNodeForTest(otherKey)!;
                var expandedBefore = before.IsExpanded;
                var checkBefore = before.CheckState;

                arrow!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                var afterArrow = dialog.SchemaNodeForTest(otherKey)!;
                var expandedAfterArrow = afterArrow.IsExpanded;

                check!.IsChecked = false;
                var afterCheck = dialog.SchemaNodeForTest(otherKey)!;

                return new
                {
                    ExpandedToggled = expandedBefore != expandedAfterArrow,
                    CheckUnchangedByArrow = checkBefore == afterArrow.CheckState,
                    ExpansionUnchangedByCheck = expandedAfterArrow == afterCheck.IsExpanded,
                    CheckChangedByCheck = afterCheck.CheckState == false,
                };
            },
            CancellationToken.None);

        Assert.True(report.ExpandedToggled);
        Assert.True(report.CheckUnchangedByArrow);
        Assert.True(report.ExpansionUnchangedByCheck);
        Assert.True(report.CheckChangedByCheck);
    }

    [Fact]
    public async Task ParentNode_TriState_LinkedToLeaves()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var dialog = CreateDialog(
                    schemas: new[] { "public", "orders", "logs" },
                    databases: new[] { DefaultDb },
                    currentDatabase: DefaultDb);
                var dbKey = "db:" + DefaultDb;

                bool? State() => dialog.SchemaNodeForTest(dbKey)!.CheckState;

                var allChecked = State();

                dialog.SetSchemaCheckForTest("orders", false);
                var partial = State();

                dialog.SetSchemaCheckForTest("public", false);
                dialog.SetSchemaCheckForTest("logs", false);
                var noneChecked = State();

                return new { allChecked, partial, noneChecked };
            },
            CancellationToken.None);

        Assert.True(report.allChecked);
        Assert.Null(report.partial);
        Assert.False(report.noneChecked);
    }

    [Fact]
    public async Task DefaultDatabaseRow_CarriesSuffix_AndBoldLabel()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var dialog = CreateDialog(
                    schemas: new[] { "public" },
                    databases: new[] { DefaultDb, "master" },
                    currentDatabase: DefaultDb);
                var node = dialog.SchemaNodeForTest("db:" + DefaultDb)!;
                return new { node.Label, node.IsDefaultDatabase };
            },
            CancellationToken.None);

        Assert.Contains("（默认数据库）", report.Label, StringComparison.Ordinal);
        Assert.True(report.IsDefaultDatabase);
    }

    [Fact]
    public async Task BottomFields_HaveDefaults_AndExpandButtons()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var dialog = CreateDialog(
                    schemas: new[] { "public" },
                    databases: new[] { DefaultDb },
                    currentDatabase: DefaultDb);
                var page = dialog.SchemasPageForTest;
                var expandButtons = WalkControls(page)
                    .OfType<Button>()
                    .Where(button => ToolTip.GetTip(button) as string == LocalizationService.Instance.Get("Schemas Expand Editor"))
                    .ToArray();
                return new
                {
                    Pattern = dialog.SchemasPatternFieldForTest.Text,
                    ObjectFilter = dialog.ObjectFilterFieldForTest.Text,
                    ExpandButtonCount = expandButtons.Length,
                };
            },
            CancellationToken.None);

        Assert.Equal("0:0", report.Pattern);
        Assert.Equal(string.Empty, report.ObjectFilter);
        Assert.Equal(2, report.ExpandButtonCount);
    }

    [Fact]
    public async Task HiddenSchemas_OnlyUncheckedLeaves_BatchNodesDoNotPollute()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var dialog = CreateDialog(
                    schemas: new[] { "public", "orders", "logs" },
                    hidden: new[] { "logs" },
                    databases: new[] { DefaultDb },
                    currentDatabase: DefaultDb);

                var initial = dialog.HiddenSchemasForTest!.ToArray();

                dialog.SetSchemaCheckForTest("orders", false);
                var afterToggle = dialog.HiddenSchemasForTest!.ToArray();

                return new { initial, afterToggle };
            },
            CancellationToken.None);

        Assert.Equal(new[] { "logs" }, report.initial);
        Assert.Equal(new[] { "logs", "orders" }, report.afterToggle.OrderBy(x => x, StringComparer.Ordinal).ToArray());
        Assert.DoesNotContain(report.afterToggle, s => s.StartsWith("__", StringComparison.Ordinal));
        Assert.DoesNotContain(report.afterToggle, s => s.Contains(":all", StringComparison.Ordinal) || s.Contains(":default", StringComparison.Ordinal) || s.Contains(":other", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ProfileRoundTrip_PersistsPatternAndObjectFilter()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var dialog = CreateDialog(
                    schemas: new[] { "public" },
                    databases: new[] { DefaultDb },
                    currentDatabase: DefaultDb);
                dialog.SchemasPatternFieldForTest.Text = "a:b";
                dialog.ObjectFilterFieldForTest.Text = "active";
                var profile = dialog.ProfileForTest()!;

                var reopened = CreateDialog(
                    schemas: new[] { "public" },
                    databases: new[] { DefaultDb },
                    currentDatabase: DefaultDb);
                // 经 Profile 回填：模拟 Prefill 路径。
                reopened.SchemasPatternFieldForTest.Text = profile.SchemasPattern ?? "0:0";
                reopened.ObjectFilterFieldForTest.Text = profile.ObjectFilter ?? string.Empty;

                return new
                {
                    profile.SchemasPattern,
                    profile.ObjectFilter,
                    ReopenedPattern = reopened.SchemasPatternFieldForTest.Text,
                    ReopenedFilter = reopened.ObjectFilterFieldForTest.Text,
                };
            },
            CancellationToken.None);

        Assert.Equal("a:b", report.SchemasPattern);
        Assert.Equal("active", report.ObjectFilter);
        Assert.Equal("a:b", report.ReopenedPattern);
        Assert.Equal("active", report.ReopenedFilter);
    }

    [Fact]
    public async Task HiddenSelection_SeedsUnchecked_AndRestoredOnReopen()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var first = CreateDialog(
                    schemas: new[] { "public", "orders", "logs" },
                    hidden: new[] { "logs" },
                    databases: new[] { DefaultDb },
                    currentDatabase: DefaultDb);
                first.SetSchemaCheckForTest("orders", false);
                var hiddenAfterEdit = first.HiddenSchemasForTest!.ToArray();

                // 重开等价路径：把上一轮隐藏集合作为新对话框的 hidden 种子传入，核对勾选态还原。
                var reopened = CreateDialog(
                    schemas: new[] { "public", "orders", "logs" },
                    hidden: hiddenAfterEdit,
                    databases: new[] { DefaultDb },
                    currentDatabase: DefaultDb);

                return new
                {
                    hiddenAfterEdit,
                    publicState = reopened.SchemaNodeForTest("public")!.CheckState,
                    ordersState = reopened.SchemaNodeForTest("orders")!.CheckState,
                    logsState = reopened.SchemaNodeForTest("logs")!.CheckState,
                };
            },
            CancellationToken.None);

        Assert.Equal(new[] { "logs", "orders" }, report.hiddenAfterEdit.OrderBy(x => x, StringComparer.Ordinal).ToArray());
        Assert.True(report.publicState);
        Assert.False(report.ordersState);
        Assert.False(report.logsState);
    }

    [Fact]
    public async Task LoaderResult_PopulatesTreeOnRefresh()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var loaderCalled = false;
                Func<string, Task<IReadOnlyList<string>>> loader = async database =>
                {
                    loaderCalled = true;
                    return new[] { "public", "audit", "logs" };
                };
                var dialog = CreateDialog(
                    schemas: null,
                    databases: new[] { DefaultDb },
                    currentDatabase: DefaultDb,
                    loader: loader);

                dialog.RefreshSchemasForTest();
                Dispatcher.UIThread.RunJobs();

                var leaves = dialog.SchemaNodesForTest().Where(node => node.IsLeaf).Select(node => node.Key).ToArray();
                return new { loaderCalled, leaves };
            },
            CancellationToken.None);

        Assert.True(report.loaderCalled);
        Assert.Contains("audit", report.leaves);
        Assert.Contains("logs", report.leaves);
        Assert.Contains("public", report.leaves);
    }

    [Fact]
    public async Task SearchFilter_KeepsMatchingLeaves_AndParentChain()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var dialog = CreateDialog(
                    schemas: new[] { "public", "orders", "logs" },
                    databases: new[] { DefaultDb },
                    currentDatabase: DefaultDb);
                dialog.SetSchemaFilterForTest("orders");
                Dispatcher.UIThread.RunJobs();

                var visible = dialog.VisibleSchemaKeysForTest();
                return new { visible };
            },
            CancellationToken.None);

        Assert.Contains("orders", report.visible);
        Assert.Contains("__all_databases__", report.visible);
        Assert.Contains("db:" + DefaultDb, report.visible);
        Assert.Contains("db:" + DefaultDb + ":other", report.visible);
    }
}
