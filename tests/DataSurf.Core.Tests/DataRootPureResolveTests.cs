using DataSurf.Core.Diagnostics;
using DataSurf.Core.Settings;

namespace DataSurf.Core.Tests;

/// <summary>
/// 数据根「纯解析 / 显式建目录」拆分回归：解析路径不得在真实 %APPDATA%\DataSurf 新建目录或写文件；
/// 写文件前由调用方显式 <see cref="DataSurfRoot.EnsureRoot"/>（或各存储写路径自建目录）负责落盘。
/// 覆盖诊断包导出这条原病灶链路：只读解析不得触发真实根的目录创建。
/// </summary>
[Collection(DataRootEnvCollection.Name)]
public sealed class DataRootPureResolveTests
{
    private const string EnvName = DataSurfRoot.DataRootEnvironmentVariable;

    [Fact]
    public void PureResolve_DoesNotCreateDirectoryAndLeavesRealAppDataUntouched()
    {
        var real = RealRoot();
        var before = Snapshot(real);

        var root = NewTempRoot();
        var previousEnv = Environment.GetEnvironmentVariable(EnvName);
        try
        {
            Environment.SetEnvironmentVariable(EnvName, root);

            Assert.Equal(root, DataSurfRoot.ResolveRoot());

            // 纯解析不得顺手建目录。
            Assert.False(Directory.Exists(root));

            var after = Snapshot(real);
            Assert.Equal(before.Exists, after.Exists);
            Assert.Equal(before.LastWriteUtc, after.LastWriteUtc);
        }
        finally
        {
            Environment.SetEnvironmentVariable(EnvName, previousEnv);
            DeleteTempRoot(root);
        }
    }

    [Fact]
    public void EnsureRoot_CreatesDirectory()
    {
        var root = Path.Combine(NewTempRoot(), "nested", "data-root");
        Assert.False(Directory.Exists(root));

        DataSurfRoot.EnsureRoot(root);

        Assert.True(Directory.Exists(root));
    }

    [Fact]
    public void EndToEnd_SaveSettingsAndExportDiagnosticsPackage_LandsInTemporaryRoot()
    {
        var root = NewTempRoot();
        var previousUiRoot = DataSurfRoot.TestAppDataRootOverride;
        try
        {
            // 走静态覆盖接缝，不依赖进程级环境变量，避免全量并行时根被其它用例改写。
            DataSurfRoot.TestAppDataRootOverride = root;
            Log.TestRootOverride = root;
            DiagnosticsPackage.TestTempRootOverride = root;

            var settings = UiSettings.CreateDefault();
            settings.ZoomPercent = 125;
            settings.Save();
            Assert.True(File.Exists(Path.Combine(root, "DataSurf", "ui.json")));

            var target = Path.Combine(root, "package.zip");
            var options = new DiagnosticsOptions(
                IncludeLogs: true,
                IncludeConnections: false,
                IncludeSettings: false,
                IncludeLocalStore: false,
                IncludeStatements: false);
            var result = DiagnosticsPackage.Export(target, options, "isolation");

            Assert.True(File.Exists(target));
            Assert.Equal(target, result.Path);
            Assert.True(Directory.Exists(Path.Combine(root, "logs")));
        }
        finally
        {
            Log.TestRootOverride = null;
            DiagnosticsPackage.TestTempRootOverride = null;
            DataSurfRoot.TestAppDataRootOverride = previousUiRoot;
            DeleteTempRoot(root);
        }
    }

    [Fact]
    public void DiagnosticsPackageExport_DoesNotCreateOrTouchRealAppData()
    {
        var real = RealRoot();
        var before = Snapshot(real);

        var root = NewTempRoot();
        var previousEnv = Environment.GetEnvironmentVariable(EnvName);
        try
        {
            Environment.SetEnvironmentVariable(EnvName, root);
            Log.TestRootOverride = root;
            DiagnosticsPackage.TestTempRootOverride = root;

            var target = Path.Combine(root, "package.zip");
            var options = new DiagnosticsOptions(
                IncludeLogs: true,
                IncludeConnections: false,
                IncludeSettings: false,
                IncludeLocalStore: false,
                IncludeStatements: false);
            DiagnosticsPackage.Export(target, options, "isolation");

            var after = Snapshot(real);
            Assert.Equal(before.Exists, after.Exists);
            Assert.Equal(before.LastWriteUtc, after.LastWriteUtc);
        }
        finally
        {
            Log.TestRootOverride = null;
            DiagnosticsPackage.TestTempRootOverride = null;
            Environment.SetEnvironmentVariable(EnvName, previousEnv);
            DeleteTempRoot(root);
        }
    }

    private static string RealRoot() => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "DataSurf");

    private static RootSnapshot Snapshot(string root)
    {
        if (!Directory.Exists(root))
        {
            return new RootSnapshot(false, null);
        }

        return new RootSnapshot(true, Directory.GetLastWriteTimeUtc(root));
    }

    private static string NewTempRoot() => Path.Combine(
        Path.GetTempPath(),
        "ds-root-pure-" + Guid.NewGuid().ToString("N")[..8]);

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

    private sealed record RootSnapshot(bool Exists, DateTime? LastWriteUtc);
}
