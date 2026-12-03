using DataSurf.Abstractions;
using DataSurf.Core.Values;

namespace DataSurf.Core.Tests;

public sealed class ValueSamplerTests
{
    [Fact]
    public void CredentialColumnDropsEverything()
    {
        var sample = new ColumnSample("password_hash", "text", 0, 10, "a", "z", new[] { "secret1" });

        var masked = ValueSampler.Apply(sample);

        Assert.Empty(masked.TopValues);
        Assert.Null(masked.RangeLow);
        Assert.Null(masked.RangeHigh);
    }

    [Fact]
    public void TextKeepsPrefixAndLengthOnly()
    {
        var sample = new ColumnSample("email", "text", 0, 2, null, null, new[] { "alice@example.com" });

        var masked = ValueSampler.Apply(sample);

        var value = Assert.Single(masked.TopValues);
        Assert.StartsWith("alice@ex…", value, StringComparison.Ordinal);
        Assert.Contains("17 字", value, StringComparison.Ordinal);
        Assert.DoesNotContain("example.com", value, StringComparison.Ordinal);
    }

    [Fact]
    public void ShortTextKeepsValueWithLength()
    {
        var sample = new ColumnSample("status", "text", 0, 2, null, null, new[] { "active" });

        var masked = ValueSampler.Apply(sample);

        Assert.Equal("active（6 字）", Assert.Single(masked.TopValues));
    }

    [Fact]
    public void NumericKeepsRangeAndDropsValues()
    {
        var sample = new ColumnSample("id", "bigint", 0, 100, "1", "800", new[] { "1", "2" });

        var masked = ValueSampler.Apply(sample);

        Assert.Empty(masked.TopValues);
        Assert.Equal("1", masked.RangeLow);
        Assert.Equal("800", masked.RangeHigh);
    }

    [Fact]
    public void BinaryGetsNoValues()
    {
        var sample = new ColumnSample("payload", "bytea", 0, 3, null, null, new[] { "\\x00" });

        var masked = ValueSampler.Apply(sample);

        Assert.Empty(masked.TopValues);
    }

    [Theory]
    [InlineData("password")]
    [InlineData("api_key")]
    [InlineData("user_token")]
    public void CredentialNamesAreDetected(string name)
    {
        Assert.True(ValueSampler.IsCredentialColumn(name));
    }
}
