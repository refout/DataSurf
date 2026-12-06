using Avalonia.Controls;

namespace DataSurf.Desktop.Connections;

/// <summary>SSH/SSL 分页：跳板机、TLS 证书与代理；字段读写复用 Transport 分部。</summary>
internal sealed partial class ConnectDialog
{
    private ScrollViewer BuildSecurityPage() => Page(
        Section("SSH 跳板机"),
        _useTunnel,
        _sshFields,
        Divider(),
        Section("TLS"),
        _useTls,
        _tlsFields,
        Divider(),
        Section("代理"),
        _useProxy,
        _proxyFields,
        Note("跳板机主机指纹与证书链校验走既有 provider 链路；本页不提供驱动下载。"));
}
