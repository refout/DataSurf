using DataSurf.Core.Localization;

namespace DataSurf.Desktop.Localization;

/// <summary>
/// 桌面层界面文案取串入口：包装 <see cref="LocalizationService"/>，供各窗口在构造时
/// 按 canonical key 取当前语言文案。带占位参数的文案用 <see cref="T(string, object[])"/> 补参；
/// 菜单标题与快捷键分开：标题走资源，快捷键为固定字面量，用 <see cref="Menu"/> 拼接。
/// </summary>
internal static class Ui
{
    /// <summary>取 canonical key 对应当前语言文案；缺失时由服务回退 en-US / key 本身。</summary>
    public static string T(string key) => LocalizationService.Instance.Get(key);

    /// <summary>取带占位参数（<c>{0}</c>、<c>{1}</c>…）的文案并补参。</summary>
    public static string T(string key, params object[] args)
    {
        var value = LocalizationService.Instance.Get(key);
        return args.Length == 0 ? value : string.Format(value, args);
    }

    /// <summary>菜单标题：标题走资源，快捷键后缀为固定字面量（如 <c>Ctrl+S</c>）。</summary>
    public static string Menu(string key, string? hotkey = null) =>
        string.IsNullOrEmpty(hotkey) ? T(key) : T(key) + "\t" + hotkey;
}
