using Avalonia.Controls;

namespace DataSurf.Desktop.Connections;

/// <summary>General 分页：数据源类型、名称、服务器/文件/ Redis 连接信息、颜色与只读/生产标记。</summary>
internal sealed partial class ConnectDialog
{
    private static readonly string[] ColorTags = ["无", "蓝", "绿", "黄", "红", "紫"];
    private readonly ComboBox _colorBox = new() { ItemsSource = ColorTags, SelectedIndex = 0 };

    private ScrollViewer BuildGeneralPage() => Page(
        Section("数据源"),
        Row("类型", _providerBox),
        Row("名称", _name),
        Divider(),
        _postgres,
        _sqlite,
        _redis,
        Divider(),
        Row("颜色", _colorBox),
        new StackPanel
        {
            Spacing = 8,
            Margin = new Avalonia.Thickness(0, 4, 0, 0),
            Children = { _readOnly, _production },
        });

    private void SyncColorTag()
    {
        var tag = _selectedDraft?.ColorTag;
        _colorBox.SelectedItem = string.IsNullOrWhiteSpace(tag) ? ColorTags[0] : tag;
    }

    private void ApplyColorTagToDraft()
    {
        if (_selectedDraft is not null && _colorBox.SelectedItem is string tag)
        {
            _selectedDraft.ColorTag = tag.Equals(ColorTags[0], StringComparison.Ordinal) ? null : tag;
        }
    }
}
