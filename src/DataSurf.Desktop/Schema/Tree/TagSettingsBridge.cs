using DataSurf.Core.Settings;

namespace DataSurf.Desktop.Schema.Tree;

/// <summary>
/// 标记色与列语言标记的设置落点桥接：结构树构造链路由 Shell 装配，
/// 这里给树、菜单与面板一个静态引用；Shell 启动后把既有 <see cref="UiSettings"/>
/// 赋给 <see cref="Current"/>。纯静态引用，不走反射或程序集装载，满足 NativeAOT 约束。
/// </summary>
internal static class TagSettingsBridge
{
    /// <summary>外壳注入的既有设置；为空时回落到默认文件。</summary>
    public static UiSettings? Current { get; set; }

    /// <summary>取当前可用设置：桥接未注入时按默认路径建一份。</summary>
    public static UiSettings Resolve() => Current ?? UiSettings.CreateDefault();
}
