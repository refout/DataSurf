using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using DataSurf.Core.Localization;

namespace DataSurf.Desktop.SelfChecks.Localization;

/// <summary>
/// i18n 伪本地化自检：切到 qps-ploc 后遍历主窗按钮 / 标签 / 分页 / 表头，
/// 断言拉长后的文案未被裁剪；输出 <c>i18n pseudo=1 clipped=0 checked=N</c>。
/// 另提供中文残留扫描，供 en-US 口径下核对覆盖范围内无硬编码中文。
/// </summary>
internal static class I18nSelfCheck
{
    private static readonly Regex CjkPattern = new(@"\p{IsCJKUnifiedIdeographs}", RegexOptions.Compiled);

    /// <summary>跑伪本地化截断自检；<paramref name="shotPath"/> 非空时把主窗渲成 PNG。</summary>
    public static async Task RunAsync(Window root, string? shotPath)
    {
        LocalizationService.Instance.Apply(Languages.Pseudo);
        await Task.Delay(300);

        var (checkedCount, clipped) = InspectWindow(root);

        Console.WriteLine($"i18n pseudo=1 clipped={clipped.Count} checked={checkedCount}");
        foreach (var item in clipped)
        {
            Console.WriteLine("i18n clipped: " + item);
        }

        if (!string.IsNullOrWhiteSpace(shotPath))
        {
            var width = (int)Math.Max(root.Bounds.Width, 320);
            var height = (int)Math.Max(root.Bounds.Height, 240);
            using var bitmap = new RenderTargetBitmap(new PixelSize(width, height), new Vector(96, 96));
            bitmap.Render(root);
            bitmap.Save(shotPath, PngBitmapEncoderOptions.Default);
            Console.WriteLine("SHOT=" + shotPath + " " + width + "x" + height + " i18n-pseudo");
        }

        await Task.CompletedTask;
    }

    /// <summary>收集当前控件树里仍含中文（CJK 统一表意文字）的文案，供 en-US 残留核对。</summary>
    public static IReadOnlyList<string> CollectCjkTexts(Window root)
    {
        var result = new List<string>();
        foreach (var control in EnumerateControls(root))
        {
            var text = ExtractText(control);
            if (!string.IsNullOrWhiteSpace(text) && CjkPattern.IsMatch(text))
            {
                result.Add(text.Trim());
            }
        }

        return result;
    }

    private static IEnumerable<Control> EnumerateControls(Window root)
    {
        yield return root;
        foreach (var descendant in root.GetVisualDescendants())
        {
            if (descendant is Control control)
            {
                yield return control;
            }
        }
    }

    /// <summary>遍历一个窗口（含弹窗）的控件树，返回已核对文案数与被裁剪条目。</summary>
    public static (int Checked, IReadOnlyList<string> Clipped) InspectWindow(Window root)
    {
        var checkedCount = 0;
        var clipped = new List<string>();
        foreach (var control in EnumerateControls(root))
        {
            Inspect(control, ref checkedCount, clipped);
        }

        return (checkedCount, clipped);
    }

    private static void Inspect(Control control, ref int checkedCount, List<string> clipped)
    {
        var text = ExtractText(control);
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        checkedCount++;
        try
        {
            control.Measure(Size.Infinity);
            var desired = control.DesiredSize;
            var bounds = control.Bounds;
            var wraps = control is TextBlock { TextWrapping: TextWrapping.Wrap };
            if (!wraps && bounds.Width > 0 && desired.Width > bounds.Width + 1)
            {
                clipped.Add(
                    $"{control.GetType().Name} text=\"{text}\" desired={desired.Width:F1} bounds={bounds.Width:F1}");
            }
        }
        catch
        {
            // 单个控件测量失败不打断整轮自检
        }
    }

    private static string? ExtractText(Control control)
    {
        switch (control)
        {
            case TextBlock block:
                return block.Text;
            case TextBox box:
                return box.Text;
            case MenuItem item:
                return item.Header?.ToString();
            case ContentControl content when content.Content is string contentText:
                return contentText;
            default:
                return null;
        }
    }
}
