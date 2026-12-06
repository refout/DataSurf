namespace DataSurf.Sql.Structure.Tests;

public sealed class SqlPairDiagnosticTests
{
    private static readonly Dictionary<string, IReadOnlyList<string>> Schema = new(StringComparer.OrdinalIgnoreCase)
    {
        ["users"] = new[] { "id", "name" },
    };

    [Fact]
    public void UnclosedStringLiteralIsReported()
    {
        var diagnostics = SqlDiagnostics.Run("select name from users where name = 'abc", Schema);

        Assert.Contains(diagnostics, static d => d.Severity == SqlDiagnosticSeverity.Error
            && d.Message.Contains("字符串引号", StringComparison.Ordinal));
    }

    [Fact]
    public void ClosedStringLiteralIsClean()
    {
        var diagnostics = SqlDiagnostics.Run("select name from users where name = 'abc'", Schema);
        Assert.DoesNotContain(diagnostics, static d => d.Message.Contains("引号", StringComparison.Ordinal));
    }

    [Fact]
    public void UnclosedBracketIdentifierIsReported()
    {
        var diagnostics = SqlDiagnostics.Run("select [order from users", Schema);

        Assert.Contains(diagnostics, static d => d.Message.Contains("方括号", StringComparison.Ordinal));
    }
}
