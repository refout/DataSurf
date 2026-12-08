using Avalonia.Controls;
using DataSurf.Core.Connections;
using DataSurf.Desktop.Schema.Tree.FilterPopup;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// 数据库筛选浮层无头回归：总开关三态联动、单库勾选回传、默认库后缀标注、
/// 勾选状态与共享架构模式表达式一致。
/// </summary>
public sealed class DatabaseFilterPopupHeadlessTests
{
    private static readonly string[] Databases = ["datasurf_cmp", "datasurf_probe", "postgres"];

    private static DatabaseFilterPopup CreatePopup()
    {
        var entries = DatabaseScopeSelection.Build(Databases, "postgres", null);
        return new DatabaseFilterPopup(entries);
    }

    [Fact]
    public async Task AllCheckedByDefault_MasterIsChecked()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var popup = CreatePopup();
                return new { popup.MasterStateForTest, Checked = popup.CheckedNamesForTest };
            },
            CancellationToken.None);

        Assert.True(report.MasterStateForTest);
        Assert.Equal(Databases, report.Checked);
    }

    [Fact]
    public async Task UncheckOne_MasterGoesIndeterminate_AndReportsChecked()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var popup = CreatePopup();
                var reported = new List<string>();
                popup.SelectionChanged += names => reported.AddRange(names);

                popup.EntryCheckForTest(0).IsChecked = false;

                return new
                {
                    Master = popup.MasterStateForTest,
                    Checked = popup.CheckedNamesForTest,
                    Reported = reported,
                };
            },
            CancellationToken.None);

        Assert.Null(report.Master);
        Assert.Equal(["datasurf_probe", "postgres"], report.Checked);
        Assert.Equal(["datasurf_probe", "postgres"], report.Reported);
    }

    [Fact]
    public async Task CheckMaster_RechecksAll()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var popup = CreatePopup();
                popup.EntryCheckForTest(0).IsChecked = false;
                popup.MasterCheckForTest.IsChecked = true;

                return new { popup.MasterStateForTest, Checked = popup.CheckedNamesForTest };
            },
            CancellationToken.None);

        Assert.True(report.MasterStateForTest);
        Assert.Equal(Databases, report.Checked);
    }

    [Fact]
    public async Task DefaultDatabaseRow_CarriesSuffix()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var popup = CreatePopup();
                var defaultRow = popup.EntryCheckForTest(2);
                var label = (defaultRow.Content as TextBlock)?.Text ?? string.Empty;
                return new { label };
            },
            CancellationToken.None);

        Assert.Contains("（默认数据库）", report.label, StringComparison.Ordinal);
    }
}
