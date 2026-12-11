using DataSurf.Abstractions;
using DataSurf.Core.Results.GridParity;

namespace DataSurf.Core.Tests.Results;

/// <summary>
/// 本地结果集谓词筛选：列 运算符 值、AND/OR 组合、LIKE、IS NULL/IS NOT NULL 与补全位置判定。
/// 全部在客户端结果集上计算，不下推 SQL。
/// </summary>
public class ExpressionFilterTests
{
    private static QueryResult BuildResult()
    {
        var columns = new[]
        {
            new ColumnInfo("id", "integer", false, 0),
            new ColumnInfo("name", "character varying", false, 1),
            new ColumnInfo("a", "integer", false, 2),
            new ColumnInfo("b", "integer", false, 3),
            new ColumnInfo("bio", "text", true, 4),
            new ColumnInfo("active", "boolean", false, 5),
            new ColumnInfo("created", "date", false, 6),
        };

        var rows = new object?[][]
        {
            new object?[] { 1, "Alice", 1, 2, "hi", true, "2024-01-01" },
            new object?[] { 150, "Bob", 3, 4, null, false, "2024-02-01" },
            new object?[] { 120, "Anna", 1, 5, "wo", true, "2024-03-01" },
            new object?[] { 90, "albert", 7, 8, null, false, "2024-04-01" },
        };

        return new QueryResult(columns, rows, rows.Length, TimeSpan.Zero, null);
    }

    private static IReadOnlyList<object?[]> Matched(QueryResult result, string filter)
    {
        var expression = ExpressionFilter.Parse(filter, result.Columns);
        return result.Rows.Where(row => ExpressionFilter.Matches(expression, result.Columns, row)).ToList();
    }

    private static List<int> MatchedIds(QueryResult result, string filter) =>
        Matched(result, filter).Select(row => (int)row[0]!).ToList();

    [Fact]
    public void PlainSubstringStillFollowsLegacyPath()
    {
        var result = BuildResult();

        var expression = ExpressionFilter.Parse("Anna", result.Columns);
        Assert.False(expression.IsPredicate);
        Assert.True(expression.IsValid);
    }

    [Fact]
    public void NumericGreaterThanReturnsMatchingRows()
    {
        var result = BuildResult();

        Assert.Equal(new[] { 150, 120 }, MatchedIds(result, "id > 100"));
    }

    [Fact]
    public void NameLikePrefixMatchesCaseInsensitiveSet()
    {
        var result = BuildResult();

        var matched = Matched(result, "name LIKE 'A%'");
        Assert.Equal(3, matched.Count);
        Assert.Equal(new[] { "Alice", "Anna", "albert" }, matched.Select(row => (string)row[1]!).ToArray());
    }

    [Fact]
    public void AndCombinationRequiresBothConditions()
    {
        var result = BuildResult();

        Assert.Equal(new[] { 1 }, MatchedIds(result, "a = 1 AND b = 2"));
    }

    [Fact]
    public void OrCombinationDiffersFromAndCombination()
    {
        var result = BuildResult();

        var andIds = MatchedIds(result, "a = 1 AND b = 2");
        var orIds = MatchedIds(result, "a = 1 OR b = 4");

        Assert.Equal(new[] { 1, 150, 120 }, orIds);
        Assert.NotEqual(andIds.Count, orIds.Count);
    }

    [Fact]
    public void IsNullMatchesOnlyEmptyCells()
    {
        var result = BuildResult();

        Assert.Equal(new[] { 150, 90 }, MatchedIds(result, "bio IS NULL"));
    }

    [Fact]
    public void IsNotNullMatchesOnlyPopulatedCells()
    {
        var result = BuildResult();

        Assert.Equal(new[] { 1, 120 }, MatchedIds(result, "bio IS NOT NULL"));
    }

    [Fact]
    public void UnknownColumnMatchesNothingWithoutFallingBackToSubstring()
    {
        var result = BuildResult();

        Assert.Empty(Matched(result, "missing_column = 1"));
    }

    [Fact]
    public void BooleanLiteralAcceptsTrueFalseAndOneZero()
    {
        var result = BuildResult();

        Assert.Equal(new[] { 1, 120 }, MatchedIds(result, "active = true"));
        Assert.Equal(new[] { 150, 90 }, MatchedIds(result, "active = 0"));
    }

    [Fact]
    public void NotLikeExcludesPrefixMatches()
    {
        var result = BuildResult();

        Assert.Equal(new[] { 150 }, MatchedIds(result, "name NOT LIKE 'A%'"));
    }

    [Fact]
    public void CompletionPositionSwitchesBySyntaxContext()
    {
        var result = BuildResult();
        var names = result.Columns.Select(column => column.Name).ToList();

        Assert.Equal(FilterCompletionPosition.Column, ExpressionFilter.DetectCompletionPosition(string.Empty, names));
        Assert.Equal(FilterCompletionPosition.Column, ExpressionFilter.DetectCompletionPosition("id > 100 AND ", names));
        Assert.Equal(FilterCompletionPosition.Column, ExpressionFilter.DetectCompletionPosition("id > 100 OR ", names));
        Assert.Equal(FilterCompletionPosition.Operator, ExpressionFilter.DetectCompletionPosition("name ", names));
        Assert.Equal(FilterCompletionPosition.Value, ExpressionFilter.DetectCompletionPosition("name = ", names));
    }
}
