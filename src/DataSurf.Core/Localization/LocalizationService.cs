namespace DataSurf.Core.Localization;

/// <summary>
/// 界面文案查询入口：持有当前语言，按静态字典查表；语言切换时触发 <see cref="Changed"/>，
/// 界面订阅后刷新文案。运行时不做资源反射取串，NativeAOT 安全。
/// </summary>
public sealed class LocalizationService
{
    /// <summary>进程内唯一实例；桌面启动时从 UiSettings.Language 应用一次。</summary>
    public static LocalizationService Instance { get; } = new();

    private string _currentLanguage = Languages.ZhCn;

    private LocalizationService()
    {
    }

    /// <summary>当前语言口径（<see cref="Languages"/> 常量之一）。</summary>
    public string CurrentLanguage => _currentLanguage;

    /// <summary>语言切换事件；参数为服务自身，订阅方据此刷新已渲染文案。</summary>
    public event EventHandler? Changed;

    /// <summary>应用指定语言；归一化后与当前一致则不触发事件。</summary>
    public void Apply(string? language)
    {
        var normalized = Languages.Normalize(language);
        if (string.Equals(normalized, _currentLanguage, StringComparison.Ordinal))
        {
            return;
        }

        _currentLanguage = normalized;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>取 canonical key 对应文案；缺失时回退 en-US，再缺失返回 key 本身。</summary>
    public string Get(string? key)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return string.Empty;
        }

        var value = Lookup(_currentLanguage, key)
                    ?? Lookup(Languages.EnUs, key)
                    ?? key;
        return _currentLanguage == Languages.Pseudo ? PseudoLocalizer.Transform(value) : value;
    }

    private static string? Lookup(string language, string key) => language switch
    {
        Languages.ZhCn => I18nResources.ZhCn.TryGetValue(key, out var zh) ? zh : null,
        Languages.EnUs => I18nResources.EnUs.TryGetValue(key, out var en) ? en : null,
        _ => I18nResources.EnUs.TryGetValue(key, out var en) ? en : null,
    };
}
