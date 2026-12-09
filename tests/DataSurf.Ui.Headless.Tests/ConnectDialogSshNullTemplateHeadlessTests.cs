using Avalonia.Controls;
using Avalonia.Threading;
using DataSurf.Abstractions;
using DataSurf.Desktop.Connections.Dialog;
using DataSurf.Desktop.Connections.Dialog.SshConfig;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// SSH 配置模板空值无头回归：下拉选中框 / 回收容器以 null 调模板时不得裸解引用崩进程。
/// 覆盖 SSH 列表 0 / 1 / 多条与已选中 / 未选 / 勾选 SSH 的组合切页，并直接断言模板 Build(null) 返回空文本。
/// </summary>
public sealed class ConnectDialogSshNullTemplateHeadlessTests
{
    private static ConnectDialog CreateDialog()
    {
        var providers = new[]
        {
            new ProviderDescriptor("postgres", "PostgreSQL", Capabilities.Metadata),
        };
        return new ConnectDialog(providers, "postgres");
    }

    private static SshConfigEntry MakeEntry(string host, int port, string user) =>
        new(SshConfigEntry.NewId(), host, port, user, Password: "pw");

    /// <summary>SSH 列表为空时，依次切过常规 / 选项 / SSH·SSL / 架构 / 高级五个页签，不抛异常。</summary>
    [Fact]
    public async Task EmptySshConfig_SwitchAllTabs_DoesNotThrow()
    {
        var session = HeadlessFixture.Session;
        await session.Dispatch(
            () =>
            {
                var dialog = CreateDialog();
                dialog.Show();

                for (var index = 0; index < dialog.PageCountForTest; index++)
                {
                    dialog.ShowPageForTest(index);
                    Dispatcher.UIThread.RunJobs();
                }
            },
            CancellationToken.None);
    }

    /// <summary>
    /// SSH 条目数 0 / 1 / 多条，与选中首条 / 未选、勾选 / 不勾选 SSH 组合，各切一遍全部页签，不抛异常。
    /// </summary>
    [Theory]
    [InlineData(0, false, false)]
    [InlineData(0, false, true)]
    [InlineData(1, false, false)]
    [InlineData(1, false, true)]
    [InlineData(1, true, false)]
    [InlineData(1, true, true)]
    [InlineData(2, false, false)]
    [InlineData(2, false, true)]
    [InlineData(2, true, false)]
    [InlineData(2, true, true)]
    public async Task SshConfigCountAndSelection_SwitchAllTabs_DoesNotThrow(int entryCount, bool selectFirst, bool useSshChecked)
    {
        var session = HeadlessFixture.Session;
        await session.Dispatch(
            () =>
            {
                var dialog = CreateDialog();
                dialog.Show();

                var entries = new List<SshConfigEntry>();
                for (var i = 0; i < entryCount; i++)
                {
                    var entry = MakeEntry($"jump-{i}.example", 22 + i, $"root{i}");
                    entries.Add(entry);
                    dialog.AddSshConfigForTest(entry);
                }

                // 未选组合显式清空选中；选中组合定位到首条。
                dialog.SshConfigBoxForTest.SelectedItem = selectFirst && entries.Count > 0 ? entries[0] : null;
                dialog.UseSshForTest.IsChecked = useSshChecked;

                for (var index = 0; index < dialog.PageCountForTest; index++)
                {
                    dialog.ShowPageForTest(index);
                    Dispatcher.UIThread.RunJobs();
                }
            },
            CancellationToken.None);
    }

    /// <summary>
    /// 直接走 ComboBox.ItemTemplate（<see cref="IDataTemplate"/>）的 Build 入口以 null 实例化，
    /// 必须返回空文本而不是抛空引用异常。
    /// </summary>
    [Fact]
    public async Task SshItemTemplate_BuildNull_ReturnsEmptyText()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var dialog = CreateDialog();
                dialog.Show();

                var template = dialog.SshConfigBoxForTest.ItemTemplate;
                Assert.NotNull(template);
                var control = template!.Build(null);
                return (control as TextBlock)?.Text;
            },
            CancellationToken.None);

        Assert.Equal(string.Empty, report);
    }
}
