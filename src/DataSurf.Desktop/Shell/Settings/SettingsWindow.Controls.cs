using Avalonia.Controls;

namespace DataSurf.Desktop.Shell.Settings;

/// <summary>
/// 旧路径页面构件门面：下拉、复选框、文本框、卡片与登记行统一委托 <see cref="SettingsWindowHost"/>；
/// 尚未迁出的页面继续经这里取构件与登记条目，迁出后再按 <see cref="ISettingsPage"/> 模式接入。
/// </summary>
internal sealed partial class SettingsWindow
{
    private static ComboBox Choice(string[] items, int selected) => SettingsWindowHost.Choice(items, selected);

    private static CheckBox Check(string label, bool isChecked) => SettingsWindowHost.Check(label, isChecked);

    private static TextBox TextBoxInput(string value) => SettingsWindowHost.TextBoxInput(value);

    private static Border Card(string title, params Control[] rows) => SettingsWindowHost.Card(title, rows);

    private static Control Page(params Control[] cards) => SettingsWindowHost.Page(cards);

    private Border RegisterRow(
        string pageKey,
        string label,
        Control field,
        string? lockKey,
        string[] keywords,
        string? hint = null) =>
        _host.RegisterRow(pageKey, label, field, lockKey, keywords, hint);

    private Control RegisterCheck(string pageKey, CheckBox box, string[] keywords) =>
        _host.RegisterCheck(pageKey, box, keywords);
}
