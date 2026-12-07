using Avalonia.Controls.ApplicationLifetimes;

namespace DataSurf.Desktop;

/// <summary>
/// 自检入口回调签名：宿主在 Debug / 显式开关下把自检程序集的入口方法包成该委托注入，
/// Desktop 只依赖这个委托，不反向引用自检程序集。
/// </summary>
/// <param name="window">主窗口实例。</param>
/// <param name="desktop">经典桌面生命周期。</param>
/// <param name="shotPath">无人值守截图落地路径。</param>
internal delegate Task SelfCheckCallback(ShellWindow window, IClassicDesktopStyleApplicationLifetime desktop, string shotPath);
