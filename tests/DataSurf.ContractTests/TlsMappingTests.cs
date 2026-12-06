using DataSurf.Abstractions;
using DataSurf.Providers.Postgres;
using Npgsql;

namespace DataSurf.ContractTests;

/// <summary>PG 各 TLS 档位与连接超时必须落到 Npgsql 连接串，不连库只组装断言。</summary>
public sealed class TlsMappingTests
{
    [Theory]
    [InlineData(TlsMode.Disable, SslMode.Disable)]
    [InlineData(TlsMode.Prefer, SslMode.Prefer)]
    [InlineData(TlsMode.Require, SslMode.Require)]
    [InlineData(TlsMode.VerifyCA, SslMode.VerifyCA)]
    [InlineData(TlsMode.VerifyFull, SslMode.VerifyFull)]
    public void Postgres_MapsTlsMode_ToNpgsqlSslMode(TlsMode mode, SslMode expected)
    {
        var profile = new ConnectionProfile(
            "postgres",
            "probe",
            "Host=db.local;Database=app",
            Tls: new TlsOptions(mode));

        var builder = new NpgsqlConnectionStringBuilder(PostgresProviderFactory.BuildConnectionString(profile));
        Assert.Equal(expected, builder.SslMode);
    }

    [Fact]
    public void Postgres_ConnectTimeout_GoesIntoBuilder()
    {
        var profile = new ConnectionProfile(
            "postgres",
            "probe",
            "Host=db.local;Database=app",
            ConnectTimeoutSeconds: 12);

        var builder = new NpgsqlConnectionStringBuilder(PostgresProviderFactory.BuildConnectionString(profile));
        Assert.Equal(12, builder.Timeout);
    }

    [Fact]
    public void VerifyCA_SelfSignedFailure_ExplainsRootCauseWithoutIgnoreHint()
    {
        var error = TlsFailureHint.Explain(
            TlsMode.VerifyCA,
            "The certificate chain was issued by an untrusted authority: self-signed certificate",
            null);

        Assert.NotNull(error);
        Assert.Equal(ProviderErrorKind.Authentication, error!.Kind);
        Assert.Contains("证书链", error.Message);
        Assert.Contains("自签", error.Message);
        Assert.DoesNotContain("忽略", error.Message, StringComparison.Ordinal);
    }
}
