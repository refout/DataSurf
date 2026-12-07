using Avalonia.Controls;

namespace DataSurf.Desktop.Connections.Dialog;

/// <summary>Options 分页：超时、时区、默认 schema、只读会话、自动提交、智能体访问、启动脚本、内省范围与空闲断开。</summary>
internal sealed partial class ConnectDialog
{
    private readonly TextBox _startupScript = Multiline(string.Empty, "连接建立后依次执行的 SQL，一行一条；留空不执行。");
    private readonly ComboBox _introspection = new()
    {
        ItemsSource = new[] { "默认", "当前 Schema", "全部" },
        SelectedIndex = 0,
    };
    private readonly ComboBox _idleDisconnect = new()
    {
        ItemsSource = new[] { "从不", "300 秒", "600 秒", "1800 秒", "3600 秒" },
        SelectedIndex = 0,
    };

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
            _allowAgent,
            Divider(),
            Section("启动与内省"),
            Row("启动脚本", _startupScript),
            Pair("内省范围", _introspection, "空闲断开", _idleDisconnect, 150));

    private static string IntrospectionValue(int index) => index switch
    {
        1 => "schema",
        2 => "all",
        _ => "default",
    };

    private static int IntrospectionIndex(string? scope) => scope?.ToLowerInvariant() switch
    {
        "schema" => 1,
        "all" => 2,
        _ => 0,
    };

    private static int? IdleDisconnectValue(int index) => index switch
    {
        1 => 300,
        2 => 600,
        3 => 1800,
        4 => 3600,
        _ => null,
    };

    private static int IdleDisconnectIndex(int? seconds) => seconds switch
    {
        300 => 1,
        600 => 2,
        1800 => 3,
        3600 => 4,
        _ => 0,
    };
}
