using System.IO.Compression;
using DataSurf.Core.Diagnostics;

namespace DataSurf.Core.Tests;

public sealed class DiagnosticsTests
{
    [Theory]
    [InlineData("Host=h;Password=secret;Database=d", "Host=h;Database=d")]
    [InlineData("Host=h;Pwd=x;Port=1", "Host=h;Port=1")]
    [InlineData("Host=h;AccessToken=t", "Host=h")]
    public void StripsSecretFields(string input, string expected) =>
        Assert.Equal(expected, DiagnosticsPackage.StripSecrets(input));

    [Fact]
    public void DefaultPackageHasNoStatements()
    {
        var target = Path.Combine(Path.GetTempPath(), "datasurf-diag-test-" + Guid.NewGuid().ToString("N") + ".zip");
        try
        {
            var result = DiagnosticsPackage.Export(target, new DiagnosticsOptions(), "test");
            Assert.True(File.Exists(target));
            Assert.DoesNotContain(result.Items, item => item.StartsWith("statements", StringComparison.Ordinal));

            using var archive = ZipFile.OpenRead(target);
            Assert.Null(archive.GetEntry("statements.txt"));
            Assert.NotNull(archive.GetEntry("manifest.json"));
            Assert.NotNull(archive.GetEntry("connections.json"));

            using var reader = new StreamReader(archive.GetEntry("manifest.json")!.Open());
            var manifest = reader.ReadToEnd();
            Assert.Contains("\"version\"", manifest, StringComparison.Ordinal);
            Assert.Contains("\"symbolsId\"", manifest, StringComparison.Ordinal);
            Assert.Contains("\"items\"", manifest, StringComparison.Ordinal);
        }
        finally
        {
            if (File.Exists(target))
            {
                File.Delete(target);
            }
        }
    }
}
