using Avalonia.Controls;
using Avalonia.Media;

namespace DataSurf.Desktop.Connections;

/// <summary>Advanced 分页：只读回显 BuildProfile 产物；驱动版本取不到时显示“未提供”。</summary>
internal sealed partial class ConnectDialog
{
    private readonly TextBox _advancedId = new() { IsReadOnly = true };
    private readonly TextBox _advancedConnection = new() { IsReadOnly = true, FontFamily = Palette.MonoFont, TextWrapping = TextWrapping.Wrap };
    private readonly TextBox _advancedDriver = new() { IsReadOnly = true, Text = "未提供" };

    private ScrollViewer BuildAdvancedPage() => Page(
        Section("连接信息"),
        Row("数据源 ID", _advancedId),
        Row("连接串", _advancedConnection),
        Row("驱动版本", _advancedDriver),
        Note("密码仅在勾选“保存密码”后写入本机凭据；未勾选时每次连接重新输入。"));

    private void RefreshAdvanced()
    {
        // 预览不改变页脚已有的错误状态，避免翻到 Advanced 就抛出半截校验提示。
        var wasErrorVisible = _error.IsVisible;
        var errorText = _error.Text;
        var profile = BuildProfile();
        _error.IsVisible = wasErrorVisible;
        _error.Text = errorText;

        _advancedId.Text = profile?.ProviderId ?? ProviderId;
        _advancedConnection.Text = profile?.ConnectionString ?? string.Empty;
        _advancedDriver.Text = "未提供";
    }
}
