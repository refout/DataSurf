using DataSurf.Abstractions;

namespace DataSurf.Desktop.Shell.Chrome;

/// <summary>
/// 事务模式标签与会话默认超时兜底；从体量已接近上限的 <see cref="ShellWindow.Sessions"/> 拆出。
/// </summary>
internal sealed partial class ShellWindow
{
    /// <summary>
    /// 命令超时与连接超时走同一条兜底链：连接未单独配置时回落设置值。
    /// </summary>
    private ConnectionProfile WithSessionDefaults(ConnectionProfile profile) =>
        profile with
        {
            CommandTimeoutSeconds = profile.CommandTimeoutSeconds ?? _settings.CommandTimeoutSeconds,
        };

    /// <summary>未开显式事务时，事务栏按当前事务模式设置显示自动 / 手动，而不是只看是否在事务中。</summary>
    private string TransactionModeLabel() =>
        _settings.TransactionMode.Equals("manual", StringComparison.OrdinalIgnoreCase)
            ? "事务：手动"
            : "事务：自动";
}
