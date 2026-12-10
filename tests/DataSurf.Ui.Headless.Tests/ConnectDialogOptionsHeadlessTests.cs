using Avalonia;
using DataSurf.Abstractions;
using DataSurf.Desktop.Connections.Dialog;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// 选项分页（P4-2 Options）往返无头回归：记住的配置重开时回填只读、启动脚本、内省范围、
/// 空闲断开；界面编辑值经 <c>BuildProfile</c> 读回模型。不依赖截图，直接读控件属性断言。
/// </summary>
public sealed class ConnectDialogOptionsHeadlessTests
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

    private static ConnectDialog CreateDialogForProviders(
        ProviderDescriptor[] providers,
        string defaultProvider,
        ConnectionProfile? last = null)
        => new ConnectDialog(providers, defaultProvider, last);

    private static void Arrange(ConnectDialog dialog)
    {
        dialog.InvalidateMeasure();
        dialog.InvalidateArrange();
        dialog.Measure(new Size(DialogWidth, DialogHeight));
        dialog.Arrange(new Rect(0, 0, DialogWidth, DialogHeight));
    }

    [Fact]
    public async Task PrefilledProfile_RestoresOptionsFieldsIntoControls()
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
                    ReadOnly: true,
                    StartupScript: "set search_path to demo",
                    IntrospectionScope: "schema",
                    IdleDisconnectSeconds: 600);
                var dialog = new ConnectDialog(providers, "postgres", last: profile);
                dialog.Show();
                Arrange(dialog);

                return new
                {
                    ReadOnly = dialog.ReadOnlyForTest.IsChecked == true,
                    StartupScript = dialog.StartupScriptField.Text,
                    Introspection = dialog.IntrospectionField.SelectedIndex,
                    IdleDisconnect = dialog.IdleDisconnectField.SelectedIndex,
                };
            },
            CancellationToken.None);

        Assert.True(report.ReadOnly);
        Assert.Equal("set search_path to demo", report.StartupScript);
        Assert.Equal(1, report.Introspection);
        Assert.Equal(2, report.IdleDisconnect);
    }

    [Fact]
    public async Task EditedOptionsFields_FlowIntoProfile()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var dialog = CreateDialog();
                dialog.Show();
                Arrange(dialog);

                dialog.ReadOnlyForTest.IsChecked = true;
                dialog.StartupScriptField.Text = "set statement_timeout to 0";
                dialog.IntrospectionField.SelectedIndex = 2;
                dialog.IdleDisconnectField.SelectedIndex = 3;

                var profile = dialog.ProfileForTest();
                return new { Profile = profile };
            },
            CancellationToken.None);

        Assert.NotNull(report.Profile);
        var profile = report.Profile!;
        Assert.True(profile.ReadOnly);
        Assert.Equal("set statement_timeout to 0", profile.StartupScript);
        Assert.Equal("all", profile.IntrospectionScope);
        Assert.Equal(1800, profile.IdleDisconnectSeconds);
    }

    [Fact]
    public async Task KeyValueProvider_DisablesIntrospectionControls_ShowsHint()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var providers = new[]
                {
                    new ProviderDescriptor("redis", "Redis", Capabilities.Query | Capabilities.KeyValue),
                };
                var dialog = CreateDialogForProviders(providers, "redis");
                Arrange(dialog);

                return new
                {
                    Enabled = dialog.IntrospectionControlsEnabledForTest,
                    HintVisible = dialog.IntrospectionUnsupportedHintVisibleForTest,
                };
            },
            CancellationToken.None);

        Assert.False(report.Enabled);
        Assert.True(report.HintVisible);
    }

    [Fact]
    public async Task RelationalProvider_KeepsIntrospectionControlsEnabled_HidesHint()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var providers = new[]
                {
                    new ProviderDescriptor("postgres", "PostgreSQL", Capabilities.Metadata),
                };
                var dialog = CreateDialogForProviders(providers, "postgres");
                Arrange(dialog);

                return new
                {
                    Enabled = dialog.IntrospectionControlsEnabledForTest,
                    HintVisible = dialog.IntrospectionUnsupportedHintVisibleForTest,
                };
            },
            CancellationToken.None);

        Assert.True(report.Enabled);
        Assert.False(report.HintVisible);
    }

    [Fact]
    public async Task Cancel_DoesNotMutateSeedProfile()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var seed = new ConnectionProfile(
                    "postgres",
                    "探针库",
                    "Host=localhost;Database=probe",
                    StartupScript: "set search_path to demo",
                    IntrospectionScope: "schema",
                    IdleDisconnectSeconds: 600);
                var dialog = CreateDialogForProviders(
                    new[] { new ProviderDescriptor("postgres", "PostgreSQL", Capabilities.Metadata) },
                    "postgres",
                    last: seed);
                Arrange(dialog);

                // 只改控件、不点 Apply/OK：已存草稿 Profile 不应被编辑值污染。
                dialog.StartupScriptField.Text = "dirty script";
                dialog.IntrospectionField.SelectedIndex = 2;
                dialog.IdleDisconnectField.SelectedIndex = 3;

                var draft = dialog.SelectedDraftForTest!;
                return new
                {
                    StartupScript = draft.Profile.StartupScript,
                    IntrospectionScope = draft.Profile.IntrospectionScope,
                    IdleDisconnectSeconds = draft.Profile.IdleDisconnectSeconds,
                };
            },
            CancellationToken.None);

        Assert.Equal("set search_path to demo", report.StartupScript);
        Assert.Equal("schema", report.IntrospectionScope);
        Assert.Equal(600, report.IdleDisconnectSeconds);
    }
}
