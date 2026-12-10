using DataSurf.Abstractions;
using DataSurf.Core.Connections;

namespace DataSurf.Desktop.Connections.Wizard;

/// <summary>
/// 向导落盘：把向导产出的连接档写进既有 <see cref="ConnectionStore"/>（connections.json + credentials.json），
/// 与外壳"连接成功后记忆连接"走同一条持久化路径；不另建设置文件，密码仍由凭据库单独存。
/// </summary>
internal static class DataSourceWizardPersistence
{
    /// <summary>保存一条新数据源；同名覆盖由 ConnectionStore 按 Id 处理。</summary>
    public static SavedConnection Save(
        ConnectionProfile profile,
        string? existingId,
        string? sshPassword,
        string? proxyPassword,
        bool saveDatabasePassword)
    {
        var store = ConnectionStore.Default;
        var saved = ToSaved(profile, existingId ?? string.Empty);
        return store.Save(
            saved,
            sshPassword: sshPassword,
            proxyPassword: proxyPassword,
            saveDatabasePassword: saveDatabasePassword);
    }

    /// <summary>连接档转成落盘记录；字段口径与外壳 ToSaved 保持一致。</summary>
    public static SavedConnection ToSaved(ConnectionProfile profile, string id) =>
        new(
            id,
            profile.Name,
            profile.ProviderId,
            profile.ConnectionString,
            profile.Environment,
            profile.ReadOnly,
            profile.Tunnel,
            false,
            profile.Tls,
            profile.Proxy,
            profile.AllowAgent,
            profile.ConnectTimeoutSeconds,
            profile.CommandTimeoutSeconds,
            profile.TimeZone,
            profile.SavePassword,
            profile.AuthMethod,
            profile.JdbcUrl,
            profile.StartupScript,
            profile.IntrospectionScope,
            profile.IdleDisconnectSeconds,
            profile.TrustStore,
            profile.Properties,
            profile.VmOptions,
            SchemasPattern: profile.SchemasPattern,
            ObjectFilter: profile.ObjectFilter,
            Comment: profile.Comment,
            ColorTag: profile.ColorTag);
}
