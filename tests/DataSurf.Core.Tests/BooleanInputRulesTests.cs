using DataSurf.Core.Values;

namespace DataSurf.Core.Tests;

/// <summary>
/// 布尔单元格快捷输入规则：首字母置值映射、三态识别与 Space 轮转顺序。
/// 字母口径对齐 DataGrip 2026.2 布尔编辑说明。
/// </summary>
public sealed class BooleanInputRulesTests
{
    [Theory]
    [InlineData('f', BooleanQuickTarget.False)]
    [InlineData('F', BooleanQuickTarget.False)]
    [InlineData('t', BooleanQuickTarget.True)]
    [InlineData('T', BooleanQuickTarget.True)]
    [InlineData('n', BooleanQuickTarget.Null)]
    [InlineData('d', BooleanQuickTarget.Default)]
    [InlineData('g', BooleanQuickTarget.Unsupported)]
    [InlineData('c', BooleanQuickTarget.Unsupported)]
    public void ResolveLetterMapsToTarget(char letter, BooleanQuickTarget expected) =>
        Assert.Equal(expected, BooleanInputRules.ResolveLetter(letter));

    [Theory]
    [InlineData('x')]
    [InlineData('1')]
    [InlineData(' ')]
    public void UnrelatedLetterHasNoTarget(char letter) =>
        Assert.Null(BooleanInputRules.ResolveLetter(letter));

    [Theory]
    [InlineData(true, BooleanCycleState.True)]
    [InlineData(false, BooleanCycleState.False)]
    [InlineData(null, BooleanCycleState.Null)]
    [InlineData("true", BooleanCycleState.True)]
    [InlineData("FALSE", BooleanCycleState.False)]
    public void StateOfRecognizesBoolean(object? value, BooleanCycleState expected) =>
        Assert.Equal(expected, BooleanInputRules.StateOf(value));

    [Fact]
    public void DbNullCountsAsNull() =>
        Assert.Equal(BooleanCycleState.Null, BooleanInputRules.StateOf(DBNull.Value));

    [Theory]
    [InlineData("yes")]
    [InlineData("DEFAULT")]
    [InlineData(42)]
    public void StateOfIgnoresNonBoolean(object? value) =>
        Assert.Null(BooleanInputRules.StateOf(value));

    [Fact]
    public void SpaceCyclesTrueFalseNull()
    {
        Assert.Equal(BooleanCycleState.False, BooleanInputRules.CycleNext(BooleanCycleState.True));
        Assert.Equal(BooleanCycleState.Null, BooleanInputRules.CycleNext(BooleanCycleState.False));
        Assert.Equal(BooleanCycleState.True, BooleanInputRules.CycleNext(BooleanCycleState.Null));
    }
}
