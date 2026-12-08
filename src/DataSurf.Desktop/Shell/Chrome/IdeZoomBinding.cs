using Avalonia.Input;

namespace DataSurf.Desktop.Shell.Chrome;

/// <summary>IDE 缩放动作：增大一档 / 减小一档 / 复位到 100%。</summary>
internal enum IdeZoomAction
{
    Increase,
    Decrease,
    Reset,
}

/// <summary>
/// IDE 缩放键位纯判定：只认 Alt+Shift+= / Alt+Shift+- / Alt+Shift+0。
/// 实拍证明 Ctrl+Alt+= 在网格编辑器焦点下无效，本工具不绑定；带 Ctrl 的组合一律不命中。
/// </summary>
internal static class IdeZoomBinding
{
    /// <summary>匹配 IDE 缩放和弦；不命中返回 null（含 Ctrl+Alt+= 这类实拍无效组合）。</summary>
    public static IdeZoomAction? Match(Key key, KeyModifiers modifiers)
    {
        var hasCtrl = modifiers.HasFlag(KeyModifiers.Control);
        var hasAlt = modifiers.HasFlag(KeyModifiers.Alt);
        var hasShift = modifiers.HasFlag(KeyModifiers.Shift);
        if (hasCtrl || !hasAlt || !hasShift)
        {
            return null;
        }

        return key switch
        {
            Key.OemPlus => IdeZoomAction.Increase,
            Key.OemMinus => IdeZoomAction.Decrease,
            Key.D0 => IdeZoomAction.Reset,
            _ => null,
        };
    }
}
