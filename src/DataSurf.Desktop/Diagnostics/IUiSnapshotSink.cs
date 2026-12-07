using Avalonia.Controls;

namespace DataSurf.Desktop.Diagnostics;

/// <summary>
/// 自检/冒烟截图注入点：Desktop 只依赖本接口，不引用自检程序集；
/// 实现由自检专用外壳在入口处注入，正常启动保持 null。
/// </summary>
internal interface IUiSnapshotSink
{
    /// <summary>把 <paramref name="target"/> 离屏渲成 PNG；渲染失败不抛断主流程，返回落地路径，失败为 null。</summary>
    string? Capture(Control? target, UiSnapshotOptions options);
}

/// <summary>一次截图的纯数据参数：场景名、显式落盘路径、尺寸与日志标签。</summary>
internal sealed record UiSnapshotOptions(string Name, string? Path, int Width, int Height, string? Tag);
