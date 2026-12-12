using DataSurf.Core.Settings;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// 偏好文件根隔离断言：<see cref="UiSettings.CreateDefault"/> 经测试覆盖根指向临时目录，
/// 临时根为空时回落代码默认值；写入临时文件后覆盖确实生效；全过程不触碰真实 %APPDATA% 路径。
/// </summary>
public sealed class SettingsRootIsolationHeadlessTests
{
    [Fact]
    public void DefaultZoomFallsBackToCodeDefaultWhenRootEmpty()
    {
        var tempRoot = NewTempRoot();
        var previous = UiSettings.TestAppDataRootOverride;
        try
        {
            UiSettings.TestAppDataRootOverride = tempRoot;

            var settings = UiSettings.CreateDefault();

            Assert.Equal(UiScale.DefaultPercent, settings.ZoomPercent);
        }
        finally
        {
            UiSettings.TestAppDataRootOverride = previous;
            DeleteTempRoot(tempRoot);
        }
    }

    [Fact]
    public void PersistedZoomIsReadBackWhenOverridePointsToTempRoot()
    {
        var tempRoot = NewTempRoot();
        var previous = UiSettings.TestAppDataRootOverride;
        try
        {
            UiSettings.TestAppDataRootOverride = tempRoot;
            var uiJson = Path.Combine(tempRoot, "DataSurf", "ui.json");
            Directory.CreateDirectory(Path.GetDirectoryName(uiJson)!);
            File.WriteAllText(uiJson, "{\"zoomPercent\":125}");

            var settings = UiSettings.CreateDefault();

            Assert.Equal(125, settings.ZoomPercent);
        }
        finally
        {
            UiSettings.TestAppDataRootOverride = previous;
            DeleteTempRoot(tempRoot);
        }
    }

    [Fact]
    public void RealAppDataPathIsUntouchedByTempRoot()
    {
        var realPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "DataSurf",
            "ui.json");
        var existedBefore = File.Exists(realPath);
        var stampBefore = existedBefore ? File.GetLastWriteTimeUtc(realPath) : DateTime.MinValue;

        var tempRoot = NewTempRoot();
        var previous = UiSettings.TestAppDataRootOverride;
        try
        {
            UiSettings.TestAppDataRootOverride = tempRoot;

            var settings = UiSettings.CreateDefault();
            settings.ZoomPercent = 150;
            settings.GridRowHeight = 40;

            var existedAfter = File.Exists(realPath);
            Assert.Equal(existedBefore, existedAfter);
            if (existedAfter)
            {
                Assert.Equal(stampBefore, File.GetLastWriteTimeUtc(realPath));
            }
        }
        finally
        {
            UiSettings.TestAppDataRootOverride = previous;
            DeleteTempRoot(tempRoot);
        }
    }

    private static string NewTempRoot() => Path.Combine(
        Path.GetTempPath(),
        "ds-settings-root-" + Guid.NewGuid().ToString("N")[..8]);

    private static void DeleteTempRoot(string root)
    {
        try
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, true);
            }
        }
        catch
        {
            // 临时目录残留不阻断测试。
        }
    }
}
