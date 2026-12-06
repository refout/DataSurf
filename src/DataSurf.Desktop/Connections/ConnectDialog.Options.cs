using Avalonia.Controls;

namespace DataSurf.Desktop.Connections;

/// <summary>Options 分页：超时、时区、默认 schema、只读会话、自动提交与智能体访问。</summary>
internal sealed partial class ConnectDialog
{
    private ScrollViewer BuildOptionsPage() => Page(
        Section("超时"),
        Pair("连接超时", _connectTimeout, "命令超时", _commandTimeout, 150),
        Row("时区", _timeZone),
        Divider(),
        Section("会话"),
        Row("默认 schema", _defaultSchema),
        Note("默认 schema 仅记录在本机草稿，连接后在结构树里切换。"),
        _optionsReadOnly,
        _autocommit,
        _allowAgent);
}
