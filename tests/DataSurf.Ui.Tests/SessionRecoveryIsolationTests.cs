using DataSurf.Desktop.Shell.Documents;

namespace DataSurf.Ui.Tests;

/// <summary>
/// 会话恢复日志落盘根隔离测试：保存/读回必须落在临时根，真实 %APPDATA%\DataSurf\recovery 存在性与写入时间前后不变。
/// </summary>
public sealed class SessionRecoveryIsolationTests
{
    [Fact]
    public void SaveAndLoadStayInTempRootNotAppData()
    {
        var root = Path.Combine(Path.GetTempPath(), "ds-recovery-root-" + Guid.NewGuid().ToString("N"));
        var before = SnapshotReal();
        try
        {
            SessionRecovery.TestRootOverride = root;
            var snapshot = new RecoverySnapshot("隔离查询", "select 1", null, "select 1", 8);
            SessionRecovery.Save(snapshot);

            var recoveryDir = Path.Combine(root, "recovery");
            Assert.True(Directory.Exists(recoveryDir));
            Assert.True(File.Exists(Path.Combine(recoveryDir, "last-query.json")));

            var loaded = SessionRecovery.Load();
            Assert.NotNull(loaded);
            Assert.Equal("隔离查询", loaded!.Title);
            Assert.Equal("select 1", loaded.Text);
            Assert.Equal(8, loaded.Caret);

            var after = SnapshotReal();
            Assert.Equal(before.Exists, after.Exists);
            Assert.Equal(before.LastWriteUtc, after.LastWriteUtc);
        }
        finally
        {
            SessionRecovery.TestRootOverride = null;
            Directory.Delete(root, recursive: true);
        }
    }

    private static (bool Exists, DateTime? LastWriteUtc) SnapshotReal()
    {
        var path = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "DataSurf",
            "recovery");
        if (!Directory.Exists(path))
        {
            return (false, null);
        }

        return (true, Directory.GetLastWriteTimeUtc(path));
    }
}
