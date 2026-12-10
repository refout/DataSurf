using Avalonia.Controls;

namespace DataSurf.Desktop.Connections.Dialog;
/// <summary>
/// 校验与默认值推导：服务端库判定、默认端口/库/用户、端口与超时解析、同名提示。
/// </summary>
internal sealed partial class ConnectDialog : Window
{

    /// <summary>主机/端口/库/用户/密码这一组三个服务端库共用，默认值按库切换。</summary>
    private static bool IsServerBacked(string id) =>
        id.Equals("postgres", StringComparison.OrdinalIgnoreCase)
        || id.Equals("mysql", StringComparison.OrdinalIgnoreCase)
        || id.Equals("sqlserver", StringComparison.OrdinalIgnoreCase);

    /// <summary>驱动真正消费 TLS 配置的数据源；SQLite 本地文件不参与网络 TLS，SSL 面板随之置灰。</summary>
    private static bool SupportsTls(string id) =>
        id.Equals("postgres", StringComparison.OrdinalIgnoreCase)
        || id.Equals("mysql", StringComparison.OrdinalIgnoreCase)
        || id.Equals("sqlserver", StringComparison.OrdinalIgnoreCase)
        || id.Equals("redis", StringComparison.OrdinalIgnoreCase);

    private static (string Port, string Database, string User) ServerDefaults(string id) =>
        id.ToLowerInvariant() switch
        {
            "mysql" => ("3306", "mysql", "root"),
            "sqlserver" => ("1433", "master", "sa"),
            _ => ("5432", "postgres", "postgres"),
        };

    /// <summary>只在字段还留着别的库的默认值时才改写，用户自己填过的内容不动。</summary>
    private void ApplyServerDefaults(string id)
    {
        var (port, database, user) = ServerDefaults(id);
        if (Blank(_port.Text) || _port.Text!.Trim() is "5432" or "3306" or "1433")
        {
            _port.Text = port;
        }

        if (Blank(_database.Text) || _database.Text!.Trim() is "postgres" or "mysql" or "master")
        {
            _database.Text = database;
        }

        if (Blank(_user.Text) || _user.Text!.Trim() is "postgres" or "root" or "sa")
        {
            _user.Text = user;
        }
    }

    private static string? Value(string connection, string key)
    {
        foreach (var part in connection.Split(';'))
        {
            var pair = part.Split('=', 2);
            if (pair.Length == 2 && pair[0].Trim().Equals(key, StringComparison.OrdinalIgnoreCase))
            {
                return pair[1].Trim();
            }
        }

        return null;
    }

    private static bool Blank(string? text) => string.IsNullOrWhiteSpace(text);

    private static int ParsePort(string? text, int fallback) =>
        int.TryParse(text?.Trim(), out var port) && port > 0 ? port : fallback;

    /// <summary>连接超时：0 号是“跟随设置”，其余按选项值；空表示不覆盖。</summary>
    private static int? TimeoutValue(ComboBox box) => box.SelectedIndex switch
    {
        1 => 5,
        2 => 15,
        3 => 30,
        4 => 60,
        _ => null,
    };

    /// <summary>命令超时：0 号跟随设置，4 号是显式不限（0），其余按秒。</summary>
    private int? CommandTimeoutValue() => _commandTimeout.SelectedIndex switch
    {
        1 => 30,
        2 => 60,
        3 => 300,
        4 => 0,
        _ => null,
    };

    /// <summary>同名连接不覆盖，提示换名；编辑旧连接时由调用方排除自身。</summary>
    internal string? DuplicateMessage(string name) =>
        _existingNames.Any(existing => existing.Equals(name, StringComparison.OrdinalIgnoreCase))
            ? "已有同名连接“" + name + "”，换个名字或先删除原连接"
            : null;

    /// <summary>跟随设置时返回空，打开会话后按全局默认时区显示。</summary>
    private string? ConnectionTimeZone()
    {
        var value = TimeZoneCatalog.Value(_timeZone.SelectedIndex);
        return value.Length == 0 ? null : value;
    }
}
