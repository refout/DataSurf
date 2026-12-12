using Avalonia;
using Avalonia.Headless;
using DataSurf.Core.Settings;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>全测试程序集共享的 headless 会话：单调度线程，避免多个会话重复注册静态服务。</summary>
internal static class HeadlessFixture
{
    private static readonly string _settingsRoot = Path.Combine(
        Path.GetTempPath(),
        "ds-headless-settings-" + Guid.NewGuid().ToString("N")[..8]);

    static HeadlessFixture()
    {
        // 所有经 CreateDefault() 的用例都落到这个临时根，避免读取本机真实 %APPDATA%\DataSurf\ui.json。
        UiSettings.TestAppDataRootOverride = _settingsRoot;
        AppDomain.CurrentDomain.ProcessExit += (_, _) =>
        {
            try
            {
                if (Directory.Exists(_settingsRoot))
                {
                    Directory.Delete(_settingsRoot, true);
                }
            }
            catch
            {
                // 临时目录残留不阻断测试。
            }
        };
    }

    /// <summary>共享临时偏好根；隔离用例改回旧值时应恢复到本目录，而不是清空。</summary>
    internal static string SharedSettingsRoot => _settingsRoot;

    public static HeadlessUnitTestSession Session { get; } = HeadlessUnitTestSession.StartNew(typeof(Application));
}
