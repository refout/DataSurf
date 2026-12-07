using Avalonia;
using Avalonia.Headless;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>全测试程序集共享的 headless 会话：单调度线程，避免多个会话重复注册静态服务。</summary>
internal static class HeadlessFixture
{
    public static HeadlessUnitTestSession Session { get; } = HeadlessUnitTestSession.StartNew(typeof(Application));
}
