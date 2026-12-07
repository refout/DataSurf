using Avalonia.Controls;

namespace DataSurf.Desktop.Editors;

internal sealed partial class LanguageInjectionPanel : Window
{
    /// <summary>自检用：某列当前持久化的语言标记；未标记返回空串。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal string InjectedLanguageForTest(string column) =>
        _settings.ColumnLanguageTags.TryGetValue(ObjectTagKeys.LanguageColumn(_reference.Name, column), out var language)
            ? language
            : string.Empty;

}
