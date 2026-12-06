using System.Net.Security;
using System.Security.Cryptography.X509Certificates;

namespace DataSurf.Abstractions;

/// <summary>
/// 自定义根证书链校验：只补“链不信任”这一种错误，主机名不符仍然拒绝。
/// </summary>
public static class ChainTrust
{
    /// <summary>
    /// 校验服务端证书链；自定义根证书受信或系统链可信时放行，主机名不符仍拒绝。
    /// </summary>
    /// <param name="certificate">服务端证书。</param>
    /// <param name="chain">系统构建的证书链，自定义根证书缺失时使用。</param>
    /// <param name="errors">SSL 策略错误集合。</param>
    /// <param name="rootCertificatePath">可选的自定义根证书文件路径。</param>
    /// <returns>校验通过返回 <see langword="true"/>，否则返回 <see langword="false"/>。</returns>
    public static bool Verify(
        X509Certificate2? certificate,
        X509Chain? chain,
        SslPolicyErrors errors,
        string? rootCertificatePath)
    {
        if (certificate is null)
        {
            return false;
        }

        if (errors == SslPolicyErrors.None)
        {
            return true;
        }

        // 主机名不符不给绕过
        if (errors.HasFlag(SslPolicyErrors.RemoteCertificateNameMismatch))
        {
            return false;
        }

        if (rootCertificatePath is { Length: > 0 } path && File.Exists(path))
        {
            using var root = X509CertificateLoader.LoadCertificateFromFile(path);
            using var custom = new X509Chain();
            custom.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
            custom.ChainPolicy.CustomTrustStore.Add(root);
            custom.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
            return custom.Build(certificate);
        }

        return chain?.Build(certificate) == true;
    }
}
