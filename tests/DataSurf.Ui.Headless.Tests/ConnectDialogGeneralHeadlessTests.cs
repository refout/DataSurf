using Avalonia;
using DataSurf.Abstractions;
using DataSurf.Desktop.Connections.Dialog;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// 常规分页（P4-2 General）往返无头回归：记住的配置重新打开时回填名称、主机、端口、库、用户、
/// 认证方式与 JDBC URL；界面编辑值能经 <c>BuildProfile</c> 读回模型。不依赖截图，直接读控件属性断言。
/// </summary>
public sealed class ConnectDialogGeneralHeadlessTests
{
    private const double DialogWidth = 996;
    private const double DialogHeight = 639;

    private static ConnectDialog CreateDialog()
    {
        var providers = new[]
        {
            new ProviderDescriptor("postgres", "PostgreSQL", Capabilities.Metadata),
        };
        return new ConnectDialog(providers, "postgres");
    }

    private static void Arrange(ConnectDialog dialog)
    {
        dialog.InvalidateMeasure();
        dialog.InvalidateArrange();
        dialog.Measure(new Size(DialogWidth, DialogHeight));
        dialog.Arrange(new Rect(0, 0, DialogWidth, DialogHeight));
    }

    [Fact]
    public async Task PrefilledProfile_RestoresGeneralFieldsIntoControls()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var providers = new[]
                {
                    new ProviderDescriptor("postgres", "PostgreSQL", Capabilities.Metadata),
                };
                var profile = new ConnectionProfile(
                    "postgres",
                    "探针库",
                    "Host=db.probe;Port=54321;Database=datasurf_probe;Username=probe;Password=secret",
                    AuthMethod: "kerberos",
                    JdbcUrl: "jdbc:postgresql://db.probe/datasurf_probe");
                var dialog = new ConnectDialog(providers, "postgres", last: profile);
                dialog.Show();
                Arrange(dialog);

                return new
                {
                    Name = dialog.NameBoxForTest.Text,
                    Host = dialog.HostFieldForTest.Text,
                    Port = dialog.PortFieldForTest.Text,
                    Database = dialog.DatabaseFieldForTest.Text,
                    User = dialog.UserFieldForTest.Text,
                    AuthMethod = dialog.AuthMethodIndexForTest,
                    JdbcUrl = dialog.JdbcUrlFieldForTest.Text,
                };
            },
            CancellationToken.None);

        Assert.Equal("探针库", report.Name);
        Assert.Equal("db.probe", report.Host);
        Assert.Equal("54321", report.Port);
        Assert.Equal("datasurf_probe", report.Database);
        Assert.Equal("probe", report.User);
        Assert.Equal(1, report.AuthMethod);
        Assert.Equal("jdbc:postgresql://db.probe/datasurf_probe", report.JdbcUrl);
    }

    [Fact]
    public async Task EditedGeneralFields_FlowIntoProfile()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var dialog = CreateDialog();
                dialog.Show();
                Arrange(dialog);

                dialog.NameBoxForTest.Text = "手工库";
                dialog.HostFieldForTest.Text = "10.0.0.10";
                dialog.PortFieldForTest.Text = "33306";
                dialog.DatabaseFieldForTest.Text = "orders";
                dialog.UserFieldForTest.Text = "root";
                dialog.PasswordFieldForTest.Text = "pw-secret";
                dialog.AuthMethodBoxForTest.SelectedIndex = 2;
                dialog.JdbcUrlFieldForTest.Text = "jdbc:mysql://10.0.0.10/orders";

                var profile = dialog.ProfileForTest();
                return new { Profile = profile };
            },
            CancellationToken.None);

        Assert.NotNull(report.Profile);
        var profile = report.Profile!;
        Assert.Equal("手工库", profile.Name);
        Assert.Equal("iam", profile.AuthMethod);
        Assert.Equal("jdbc:mysql://10.0.0.10/orders", profile.JdbcUrl);
        // 填了 JDBC URL 时连接串按设计以 URL 覆盖，不再回拼主机/端口段。
        Assert.Equal("jdbc:mysql://10.0.0.10/orders", profile.ConnectionString);
    }

    [Fact]
    public async Task ServerFields_ComposeConnectionString_WhenUrlBlank()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var dialog = CreateDialog();
                dialog.Show();
                Arrange(dialog);

                dialog.NameBoxForTest.Text = "手工库";
                dialog.HostFieldForTest.Text = "10.0.0.10";
                dialog.PortFieldForTest.Text = "33306";
                dialog.DatabaseFieldForTest.Text = "orders";
                dialog.UserFieldForTest.Text = "root";
                dialog.PasswordFieldForTest.Text = "pw-secret";

                var profile = dialog.ProfileForTest();
                return new { Profile = profile };
            },
            CancellationToken.None);

        Assert.NotNull(report.Profile);
        var profile = report.Profile!;
        Assert.Contains("Host=10.0.0.10", profile.ConnectionString, StringComparison.Ordinal);
        Assert.Contains("Port=33306", profile.ConnectionString, StringComparison.Ordinal);
        Assert.Contains("Database=orders", profile.ConnectionString, StringComparison.Ordinal);
        Assert.Contains("Username=root", profile.ConnectionString, StringComparison.Ordinal);
    }

    [Fact]
    public async Task PrefilledProfile_RestoresCommentAndColorTag()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var providers = new[]
                {
                    new ProviderDescriptor("postgres", "PostgreSQL", Capabilities.Metadata),
                };
                var profile = new ConnectionProfile(
                    "postgres",
                    "探针库",
                    "Host=db.probe;Database=probe",
                    Comment: "压测备用库",
                    ColorTag: "绿");
                var dialog = new ConnectDialog(providers, "postgres", last: profile);
                dialog.Show();
                Arrange(dialog);

                return new
                {
                    Comment = dialog.CommentFieldForTest.Text,
                    CommentVisible = dialog.CommentRowVisibleForTest,
                    ColorTag = dialog.ColorTagForTest,
                };
            },
            CancellationToken.None);

        Assert.Equal("压测备用库", report.Comment);
        Assert.True(report.CommentVisible);
        Assert.Equal("绿", report.ColorTag);
    }

    [Fact]
    public async Task EditedCommentAndColorTag_FlowIntoProfile()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var dialog = CreateDialog();
                dialog.Show();
                Arrange(dialog);

                dialog.CommentFieldForTest.Text = "归档库";
                dialog.ColorBoxForTest.SelectedIndex = 1;

                var profile = dialog.ProfileForTest();
                return new { Profile = profile };
            },
            CancellationToken.None);

        Assert.NotNull(report.Profile);
        var profile = report.Profile!;
        Assert.Equal("归档库", profile.Comment);
        Assert.Equal("蓝", profile.ColorTag);
    }

    [Fact]
    public async Task DuplicateName_RejectsWithErrorHint()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var providers = new[]
                {
                    new ProviderDescriptor("postgres", "PostgreSQL", Capabilities.Metadata),
                };
                var dialog = new ConnectDialog(providers, "postgres", existingNames: new[] { "重名库" });
                dialog.Show();
                Arrange(dialog);

                dialog.NameBoxForTest.Text = "重名库";
                dialog.HostFieldForTest.Text = "localhost";
                dialog.DatabaseFieldForTest.Text = "db";
                dialog.UserFieldForTest.Text = "u";

                var profile = dialog.ProfileForTest();
                return new { Profile = profile, Error = dialog.ErrorMessageForTest };
            },
            CancellationToken.None);

        Assert.Null(report.Profile);
        Assert.NotNull(report.Error);
        Assert.Contains("同名", report.Error);
    }

    [Fact]
    public async Task Cancel_DiscardsUnappliedEdits()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var dialog = CreateDialog();
                dialog.Show();
                Arrange(dialog);

                var closed = false;
                dialog.Closed += (_, _) => closed = true;
                dialog.CommentFieldForTest.Text = "不该落盘";
                dialog.RequestCancelForTest();

                return new { Closed = closed, DraftComment = dialog.SelectedDraftForTest!.Profile.Comment };
            },
            CancellationToken.None);

        Assert.True(report.Closed);
        Assert.Null(report.DraftComment);
    }
}
