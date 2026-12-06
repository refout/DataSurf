using Avalonia.Controls;
using DataSurf.Core.Schema;

namespace DataSurf.Desktop.Schema.Dependency;

/// <summary>
/// 依赖关系弹窗：列出引用者与被引用对象，只读展示。
/// 目录不覆盖或查不到时给一句如实说明，不列编造的关系。
/// </summary>
internal static class DefinitionDependencyPopup
{
    /// <summary>
    /// 弹出依赖关系列表。
    /// </summary>
    /// <param name="owner">宿主窗口，可为空。</param>
    /// <param name="title">弹窗标题。</param>
    /// <param name="entries">依赖条目。</param>
    /// <param name="unsupportedNote">目录不支持时的提示文案。</param>
    public static InfoWindow Show(Window? owner, string title, IReadOnlyList<DependencyEntry> entries, string? unsupportedNote)
    {
        var detail = entries.Count == 0
            ? unsupportedNote ?? "目录没有返回此对象的依赖记录。"
            : string.Join(Environment.NewLine, entries.Select(Format));

        var window = new InfoWindow(title, "依赖与引用", detail);
        if (owner is null)
        {
            window.Show();
        }
        else
        {
            window.Show(owner);
        }

        return window;
    }

    private static string Format(DependencyEntry entry)
    {
        var detail = string.IsNullOrEmpty(entry.Detail) ? string.Empty : "  (" + entry.Detail + ")";
        return entry.Direction + "  " + entry.Kind + "  " + entry.QualifiedName + detail;
    }
}
