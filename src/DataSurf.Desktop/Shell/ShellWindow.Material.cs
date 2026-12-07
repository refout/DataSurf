using Avalonia.Controls;
using Avalonia.Media;
using DataSurf.Core.Diagnostics;
using DataSurf.Desktop.Schema.Tree;

namespace DataSurf.Desktop.Shell;

/// <summary>
/// 主窗材质接线：Mica 只上主窗；环境不支持时由 <see cref="MaterialSupport"/> 回退纯色并记诊断日志。
/// 临时弹窗/浮层的亚克力材质见 <see cref="TransientMaterial"/>。
/// </summary>
internal sealed partial class ShellWindow
{
    /// <summary>自检取：当前实际生效材质（solid / mica / acrylic）。</summary>
    internal string ActiveMaterial { get; private set; } = "solid";

    /// <summary>自检取：回退原因码；空串表示未回退。</summary>
    internal string ActiveMaterialReason { get; private set; } = string.Empty;

    private void ApplyWindowMaterial()
    {
        var caps = MaterialSupport.Detect();
        var (material, reason) = MaterialSupport.Resolve(_settings.WindowMaterial, caps);
        ActiveMaterial = material;
        ActiveMaterialReason = reason;

        TransparencyLevelHint = material switch
        {
            "mica" => new[] { WindowTransparencyLevel.Mica },
            "acrylic" => new[] { WindowTransparencyLevel.AcrylicBlur },
            _ => new[] { WindowTransparencyLevel.None },
        };

        // 材质层与内容层之间保留不透明底板：仅主窗标题栏与空白区透材质，编辑器/网格/树仍是纯色底板。
        Background = material == "solid" ? Palette.Background : Brushes.Transparent;

        if (reason.Length > 0)
        {
            Log.Warn("material", "fallback", $"requested={_settings.WindowMaterial} reason={reason}");
        }
    }
}

/// <summary>临时弹窗/浮层的亚克力材质接线；环境回退时保持纯色。</summary>
internal static class TransientMaterial
{
    public static void Apply(Window window)
    {
        var requested = TagSettingsBridge.Resolve().WindowMaterial;
        var caps = MaterialSupport.Detect();
        var (material, _) = MaterialSupport.Resolve(requested, caps);
        if (material == "solid")
        {
            window.TransparencyLevelHint = new[] { WindowTransparencyLevel.None };
            window.Background = Palette.Surface;
            return;
        }

        // 弹窗统一走亚克力；云母仅限主窗，不在浮层上使用。内容底板由各窗口自行加不透明 Border 保留对比度。
        window.TransparencyLevelHint = new[] { WindowTransparencyLevel.AcrylicBlur };
        window.Background = Brushes.Transparent;
    }
}
