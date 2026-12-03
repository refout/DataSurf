using DataSurf.Abstractions;

namespace DataSurf.Core.Tests;

/// <summary>完全校验失败只给换证书或降级两条路，不能提示忽略证书。</summary>
public sealed class TlsFailureHintTests
{
    [Fact]
    public void Explain_VerifyFullCertificateFailure_PointsToRootCertificate()
    {
        var error = TlsFailureHint.Explain(
            TlsMode.VerifyFull,
            "The remote certificate is invalid because of errors in the certificate chain: UntrustedRoot",
            null);

        Assert.NotNull(error);
        Assert.Equal(ProviderErrorKind.Authentication, error!.Kind);
        Assert.Contains("根证书", error.Message);
        Assert.Contains("要求加密", error.Message);
        Assert.DoesNotContain("忽略", error.Message);
    }

    [Fact]
    public void Explain_VerifyFullWithoutTls_ExplainsServerSide()
    {
        var error = TlsFailureHint.Explain(
            TlsMode.VerifyFull,
            "The server does not support SSL connections.",
            null);

        Assert.NotNull(error);
        Assert.Contains("未提供 TLS", error!.Message);
    }

    [Fact]
    public void Explain_OtherModes_ReturnsNull()
    {
        Assert.Null(TlsFailureHint.Explain(TlsMode.Require, "certificate chain error", null));
        Assert.Null(TlsFailureHint.Explain(TlsMode.Prefer, "SSL handshake failed", null));
    }
}
