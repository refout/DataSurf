using Avalonia;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using DataSurf.Abstractions;
using DataSurf.Core;
using DataSurf.Core.Settings;
using DataSurf.Desktop.Shell.Chrome;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// 启动延迟项必达：主窗 Show + 布局 + 调度任务跑完后，首屏编辑器 / 网格 / 结构树 / 状态条
/// 均已就位；改为首次访问才构造的用法高亮控制器，此刻也必须能取到且转换器已挂到编辑器上，
/// 不允许出现“延迟后丢失”的悬空成员。
/// </summary>
[Collection(ShellWindowStaticStateCollection.Name)]
public sealed class StartupDeferredWorkHeadlessTests
{
    [Fact]
    public async Task 主窗打开后延迟构造项已就位且可用()
    {
        await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var settings = UiSettings.CreateDefault();
                var host = new SessionHost(Array.Empty<IProviderFactory>());
                var window = new ShellWindow(host, settings);
                try
                {
                    window.Show();
                    window.Measure(new Size(1280, 800));
                    window.Arrange(new Rect(0, 0, 1280, 800));
                    Dispatcher.UIThread.RunJobs();

                    Assert.NotNull(window.EditorForTest);
                    Assert.NotNull(window.CurrentGridForTest);
                    Assert.True(window.StructureTreeVisibleForTest);
                    Assert.NotNull(window.StatusForTest);

                    // 用法高亮控制器原本在 ctor 内联构造，现改为首次访问惰性构造；这里触发一次访问，
                    // 断言它已完成构造且转换器确实挂进编辑器行转换器集合，而非空引用。
                    var controller = window.UsageController;
                    Assert.NotNull(controller.Transformer);
                    Assert.Contains(
                        controller.Transformer,
                        window.EditorForTest.TextArea.TextView.LineTransformers);
                }
                finally
                {
                    window.Close();
                }
            },
            CancellationToken.None);
    }

    private static void EnsureTheme()
    {
        if (Application.Current!.Styles.Count == 0)
        {
            Application.Current.Styles.Add(new FluentTheme());
            Application.Current.Styles.Add(
                new StyleInclude(new Uri("avares://AvaloniaEdit/"))
                {
                    Source = new Uri("avares://AvaloniaEdit/Themes/Fluent/AvaloniaEdit.xaml"),
                });
        }
    }
}
