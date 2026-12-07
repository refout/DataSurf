using Avalonia.Controls;

namespace DataSurf.Desktop.Schema.Windows;

internal sealed partial class ColorRuleSettingsPanel : Window
{
    // 仅供测试/自检使用：产品代码不得调用。
    internal int RuleCountForTest => _settings.ColorRules.Count;

    // 仅供测试/自检使用：产品代码不得调用。
    internal IReadOnlyList<ColorRule> RulesForTest => _settings.ColorRules;

    // 仅供测试/自检使用：产品代码不得调用。
    internal void AddRuleForTest(string kind, string pattern, string color)
    {
        _settings.ColorRules.Add(new ColorRule(kind, pattern, color));
        _settings.Save();
        RefreshList();
        _onChanged?.Invoke(_settings);
    }

}
