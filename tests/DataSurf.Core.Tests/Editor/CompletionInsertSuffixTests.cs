using DataSurf.Core.Editor;

namespace DataSurf.Core.Tests.Editor;

/// <summary>补全插入后缀规则：关键字后补一个空格，标识符（表名 / 列名 / 函数等）不补。</summary>
public sealed class CompletionInsertSuffixTests
{
    [Fact]
    public void Keyword_AddsOneTrailingSpace()
    {
        Assert.Equal(" ", CompletionInsertSuffix.ForKind("keyword"));
    }

    [Theory]
    [InlineData("column")]
    [InlineData("table")]
    [InlineData("cte")]
    [InlineData("function")]
    [InlineData("")]
    public void Identifier_AddsNoTrailingSpace(string kind)
    {
        Assert.Equal(string.Empty, CompletionInsertSuffix.ForKind(kind));
    }
}
