using DataSurf.Core.Settings;

namespace DataSurf.Core.Tests;

/// <summary>
/// 数据根环境变量覆盖断言：<c>DS_DATASURF_DATA_ROOT</c> 把设置 / 连接 / 历史 / 日志 / 崩溃 / 恢复 / 审计
/// 整体指向临时根；优先级 internal 测试覆盖 &gt; 环境变量 &gt; 默认 ApplicationData\DataSurf；
/// 非法根回退默认且不抛崩。全过程不触碰真实 %APPDATA%\DataSurf\ui.json。
/// </summary>
[Collection(DataRootEnvCollection.Name)]
public sealed class DataRootOverrideTests
{
    private const string EnvName = DataSurfRoot.DataRootEnvironmentVariable;

    [Fact]
    public void NoOverrideAndNoEnv_ResolvesToDefaultAppData()
    {
        var previousOverride = UiSettings.TestAppDataRootOverride;
        var previousEnv = Environment.GetEnvironmentVariable(EnvName);
        try
        {
            UiSettings.TestAppDataRootOverride = null;
            Environment.SetEnvironmentVariable(EnvName, null);

            var root = DataSurfRoot.ResolveRoot();

            var expected = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "DataSurf");
            Assert.Equal(expected, root);
        }
        finally
        {
            UiSettings.TestAppDataRootOverride = previousOverride;
            Environment.SetEnvironmentVariable(EnvName, previousEnv);
        }
    }

    [Fact]
    public void EnvRoot_IsResolvedAndUiJsonLandsInside()
    {
        var root = NewTempRoot();
        var previousEnv = Environment.GetEnvironmentVariable(EnvName);
        try
        {
            Environment.SetEnvironmentVariable(EnvName, root);

            Assert.Equal(root, DataSurfRoot.ResolveRoot());

            var settings = UiSettings.CreateDefault();
            settings.ZoomPercent = 125;
            settings.Save();

            var uiJson = Path.Combine(root, "ui.json");
            Assert.True(File.Exists(uiJson));
        }
        finally
        {
            Environment.SetEnvironmentVariable(EnvName, previousEnv);
            DeleteTempRoot(root);
        }
    }

    [Fact]
    public void PureResolve_DoesNotCreateDirectory_ExplicitEnsureRootCreatesIt()
    {
        var root = Path.Combine(NewTempRoot(), "nested", "data-root");
        Assert.False(Directory.Exists(root));

        var previousEnv = Environment.GetEnvironmentVariable(EnvName);
        try
        {
            Environment.SetEnvironmentVariable(EnvName, root);

            Assert.Equal(root, DataSurfRoot.ResolveRoot());
            Assert.False(Directory.Exists(root));

            DataSurfRoot.EnsureRoot(root);
            Assert.True(Directory.Exists(root));
        }
        finally
        {
            Environment.SetEnvironmentVariable(EnvName, previousEnv);
            DeleteTempRoot(Path.GetDirectoryName(root)!);
        }
    }

    [Fact]
    public void InternalOverride_TakesPrecedenceOverEnv()
    {
        var envRoot = NewTempRoot();
        var internalRoot = NewTempRoot();
        var previousOverride = UiSettings.TestAppDataRootOverride;
        var previousEnv = Environment.GetEnvironmentVariable(EnvName);
        try
        {
            Environment.SetEnvironmentVariable(EnvName, envRoot);
            UiSettings.TestAppDataRootOverride = internalRoot;

            var root = DataSurfRoot.ResolveRoot();

            var expected = Path.Combine(internalRoot, "DataSurf");
            Assert.Equal(expected, root);
            Assert.DoesNotContain(envRoot, root);
        }
        finally
        {
            UiSettings.TestAppDataRootOverride = previousOverride;
            Environment.SetEnvironmentVariable(EnvName, previousEnv);
            DeleteTempRoot(envRoot);
            DeleteTempRoot(internalRoot);
        }
    }

    [Fact]
    public void EndToEnd_EnvRootWriteReadback_LeavesRealAppDataUiJsonUntouched()
    {
        var real = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "DataSurf",
            "ui.json");
        var existedBefore = File.Exists(real);
        var beforeBytes = existedBefore ? File.ReadAllBytes(real) : null;

        var root = NewTempRoot();
        var previousEnv = Environment.GetEnvironmentVariable(EnvName);
        try
        {
            Environment.SetEnvironmentVariable(EnvName, root);

            var settings = UiSettings.CreateDefault();
            settings.ZoomPercent = 150;
            settings.GridRowHeight = 40;
            settings.Save();

            var reloaded = UiSettings.CreateDefault();
            Assert.Equal(150, reloaded.ZoomPercent);

            var existedAfter = File.Exists(real);
            Assert.Equal(existedBefore, existedAfter);
            if (existedAfter)
            {
                Assert.Equal(beforeBytes, File.ReadAllBytes(real));
            }
        }
        finally
        {
            Environment.SetEnvironmentVariable(EnvName, previousEnv);
            DeleteTempRoot(root);
        }
    }

    [Fact]
    public void EmptyEnvRoot_FallsBackToDefault()
    {
        var previousEnv = Environment.GetEnvironmentVariable(EnvName);
        try
        {
            Environment.SetEnvironmentVariable(EnvName, string.Empty);

            var root = DataSurfRoot.ResolveRoot();
            var expected = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "DataSurf");
            Assert.Equal(expected, root);
        }
        finally
        {
            Environment.SetEnvironmentVariable(EnvName, previousEnv);
        }
    }

    [Fact]
    public void EnvRootPointingAtFile_FallsBackToDefault()
    {
        var file = Path.Combine(NewTempRoot(), "not-a-dir.json");
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, "{}");
        var previousEnv = Environment.GetEnvironmentVariable(EnvName);
        try
        {
            Environment.SetEnvironmentVariable(EnvName, file);

            var root = DataSurfRoot.ResolveRoot();
            var expected = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "DataSurf");
            Assert.Equal(expected, root);
        }
        finally
        {
            Environment.SetEnvironmentVariable(EnvName, previousEnv);
            DeleteTempRoot(Path.GetDirectoryName(file)!);
        }
    }

    private static string NewTempRoot() => Path.Combine(
        Path.GetTempPath(),
        "ds-data-root-" + Guid.NewGuid().ToString("N")[..8]);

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
