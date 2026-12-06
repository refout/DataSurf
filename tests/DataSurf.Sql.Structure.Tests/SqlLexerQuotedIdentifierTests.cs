namespace DataSurf.Sql.Structure.Tests;

public sealed class SqlLexerQuotedIdentifierTests
{
    [Fact]
    public void TokenizesBacktickAndBracketIdentifiersAsQuoted()
    {
        var backtick = SqlLexer.Tokenize("select `users`.`id` from `users`");
        var bracket = SqlLexer.Tokenize("select [users].[id] from [users]");

        Assert.Equal(3, backtick.Count(token => token.Kind == SqlTokenKind.QuotedIdentifier));
        Assert.Equal(3, bracket.Count(token => token.Kind == SqlTokenKind.QuotedIdentifier));
    }
}
