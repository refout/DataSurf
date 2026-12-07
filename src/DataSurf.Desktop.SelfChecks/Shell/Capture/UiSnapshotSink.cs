using Avalonia.Controls;
using DataSurf.Desktop.Diagnostics;

namespace DataSurf.Desktop.SelfChecks.Shell.Capture;

/// <summary>
/// <see cref="IUiSnapshotSink"/> 的自检侧实现：显式路径走 <see cref="UiSmokeCapture"/>，
/// 未给路径时落到 Tree5b 批次产物目录；渲染失败不抛断主流程。
/// </summary>
internal sealed class UiSnapshotSink : IUiSnapshotSink
{
    /// <inheritdoc />
    public string? Capture(Control? target, UiSnapshotOptions options)
    {
        if (options.Path is not null)
        {
            return UiSmokeCapture.Png(target, options.Path, options.Tag ?? options.Name);
        }

        return target is null
            ? null
            : Tree5bSnapshot.Capture(target, options.Name, options.Width, options.Height);
    }
}
