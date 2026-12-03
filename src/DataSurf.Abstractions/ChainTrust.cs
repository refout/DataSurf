using System.Net.Security;
using System.Security.Cryptography.X509Certificates;

namespace DataSurf.Abstractions;

/// <summary>
/// 自定义根证书链校验：只补“链不信任”这一种错误，主机名不符仍然拒绝。
/// </summary>
public static class ChainTrust
{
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
