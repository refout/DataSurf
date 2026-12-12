using DataSurf.Core.Diagnostics;

namespace DataSurf.Core.Tests;

/// <summary>
/// 诊断/崩溃/诊断包落盘根隔离测试：写出必须落在临时根，真实 %APPDATA%\DataSurf 子目录的存在性与最新写入时间前后不变。
/// </summary>
public sealed class DiagnosticsRootIsolationTests
{
    private sealed record RealDirSnapshot(bool Exists, DateTime? LastWriteUtc);

    [Fact]
    public void LogWritesToTempRootNotAppData()
    {
        var root = NewTempRoot();
        var before = SnapshotReal("logs");
        try
        {
            Log.TestRootOverride = root;
            Log.Info("isolation", "root-check", 1.0, "detail=***");

            var logsDir = Path.Combine(root, "logs");
            Assert.True(Directory.Exists(logsDir));
            Assert.NotEmpty(Directory.GetFiles(logsDir, "datasurf-*.log"));

            var after = SnapshotReal("logs");
            Assert.Equal(before.Exists, after.Exists);
            Assert.Equal(before.LastWriteUtc, after.LastWriteUtc);
        }
        finally
        {
            Log.TestRootOverride = null;
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void CrashReporterWritesToTempRootNotAppData()
    {
        var root = NewTempRoot();
        var before = SnapshotReal("crash");
        try
        {
            CrashReporter.TestRootOverride = root;
            CrashReporter.Write("test", new InvalidOperationException("isolation-boom"));

            var crashDir = Path.Combine(root, "crash");
            Assert.True(Directory.Exists(crashDir));
            Assert.NotEmpty(Directory.GetFiles(crashDir, "crash-*.txt"));

            var after = SnapshotReal("crash");
            Assert.Equal(before.Exists, after.Exists);
            Assert.Equal(before.LastWriteUtc, after.LastWriteUtc);
        }
        finally
        {
            CrashReporter.TestRootOverride = null;
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void DiagnosticsPackageExportStagesInTempAndLeavesAppDataUntouched()
    {
        var root = NewTempRoot();
        var target = Path.Combine(root, "package.zip");
        var before = SnapshotReal(string.Empty);
        try
        {
            Log.TestRootOverride = root;
            DiagnosticsPackage.TestTempRootOverride = root;

            var options = new DiagnosticsOptions(
                IncludeLogs: true,
                IncludeConnections: false,
                IncludeSettings: false,
                IncludeLocalStore: false,
                IncludeStatements: false);
            var result = DiagnosticsPackage.Export(target, options, "isolation");

            Assert.True(File.Exists(target));
            Assert.Equal(target, result.Path);

            // ① 打包暂存目录由 Export 在 finally 清理：独立根下不得残留 datasurf-diag-* 暂存目录。
            //    暂存根经测试接缝指到本用例独立根，不扫全局系统 Temp，并行用例的暂存目录互不干扰。
            Assert.Empty(Directory.GetDirectories(root, "datasurf-diag-*"));

            // ② 真实 AppData 未被创建/写入：存在性与最新写入时间前后不变。
            var after = SnapshotReal(string.Empty);
            Assert.Equal(before.Exists, after.Exists);
            Assert.Equal(before.LastWriteUtc, after.LastWriteUtc);
        }
        finally
        {
            DiagnosticsPackage.TestTempRootOverride = null;
            Log.TestRootOverride = null;
            Directory.Delete(root, recursive: true);
        }
    }

    private static string NewTempRoot() =>
        Path.Combine(Path.GetTempPath(), "ds-diag-root-" + Guid.NewGuid().ToString("N"));

    private static RealDirSnapshot SnapshotReal(string subDir)
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        var path = string.IsNullOrEmpty(subDir)
            ? Path.Combine(appData, "DataSurf")
            : Path.Combine(appData, "DataSurf", subDir);
        if (!Directory.Exists(path))
        {
            return new RealDirSnapshot(false, null);
        }

        return new RealDirSnapshot(true, Directory.GetLastWriteTimeUtc(path));
    }
}
