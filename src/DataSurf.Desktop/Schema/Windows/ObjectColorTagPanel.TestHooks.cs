using Avalonia.Controls;

namespace DataSurf.Desktop.Schema.Windows;

internal sealed partial class ObjectColorTagPanel : Window
{
    /// <summary>自检用：当前对象落库的颜色值；未标记返回空串。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal string SelectedColorForTest =>
        _settings.ObjectColorTags.TryGetValue(ObjectTagKeys.ColorObject(_reference.Container, _reference.Name), out var hex)
            ? hex
            : string.Empty;

}
