using DataSurf.Core.Editor;

namespace DataSurf.Core.Tests.Editor;

/// <summary>补全浮层按键处置规则：DataGrip 口径，接受补全不等于提交语句。</summary>
public sealed class CompletionAcceptPolicyTests
{
    public static IEnumerable<object[]> AcceptCases()
    {
        yield return new object[] { CompletionKeyKind.Enter };
        yield return new object[] { CompletionKeyKind.Tab };
    }

    [Theory]
    [MemberData(nameof(AcceptCases))]
    public void OpenWithSelection_EnterOrTab_Accepts(CompletionKeyKind key)
    {
        var outcome = CompletionAcceptPolicy.Decide(isOpen: true, hasSelection: true, candidateCount: 3, key);

        Assert.Equal(CompletionOutcome.Accept, outcome);
    }

    [Fact]
    public void OpenWithoutSelection_Enter_PassesThrough()
    {
        var outcome = CompletionAcceptPolicy.Decide(isOpen: true, hasSelection: false, candidateCount: 3, CompletionKeyKind.Enter);

        Assert.Equal(CompletionOutcome.PassThrough, outcome);
    }

    [Fact]
    public void OpenWithoutSelection_Tab_PassesThrough()
    {
        var outcome = CompletionAcceptPolicy.Decide(isOpen: true, hasSelection: false, candidateCount: 3, CompletionKeyKind.Tab);

        Assert.Equal(CompletionOutcome.PassThrough, outcome);
    }

    [Fact]
    public void Open_Escape_ClosesOnly()
    {
        var outcome = CompletionAcceptPolicy.Decide(isOpen: true, hasSelection: true, candidateCount: 3, CompletionKeyKind.Escape);

        Assert.Equal(CompletionOutcome.CloseOnly, outcome);
    }

    [Fact]
    public void Closed_Escape_PassesThrough()
    {
        var outcome = CompletionAcceptPolicy.Decide(isOpen: false, hasSelection: false, candidateCount: 0, CompletionKeyKind.Escape);

        Assert.Equal(CompletionOutcome.PassThrough, outcome);
    }

    [Fact]
    public void Closed_Enter_PassesThrough()
    {
        var outcome = CompletionAcceptPolicy.Decide(isOpen: false, hasSelection: false, candidateCount: 0, CompletionKeyKind.Enter);

        Assert.Equal(CompletionOutcome.PassThrough, outcome);
    }

    [Fact]
    public void OpenButNoCandidates_Enter_DoesNotSwallowKey()
    {
        var outcome = CompletionAcceptPolicy.Decide(isOpen: true, hasSelection: false, candidateCount: 0, CompletionKeyKind.Enter);

        Assert.Equal(CompletionOutcome.PassThrough, outcome);
    }

    [Fact]
    public void OtherKey_PassesThrough()
    {
        var outcome = CompletionAcceptPolicy.Decide(isOpen: true, hasSelection: true, candidateCount: 3, CompletionKeyKind.Other);

        Assert.Equal(CompletionOutcome.PassThrough, outcome);
    }

    [Fact]
    public void AcceptOnlyArisesFromEnterOrTabWithSelection()
    {
        // 不变式：Accept 只可能来自回车 / Tab 且有选中项；策略层不存在「接受之后再提交」的动作。
        foreach (var key in Enum.GetValues<CompletionKeyKind>())
        {
            foreach (var hasSelection in new[] { false, true })
            {
                var outcome = CompletionAcceptPolicy.Decide(isOpen: true, hasSelection: hasSelection, candidateCount: 2, key);
                if (outcome == CompletionOutcome.Accept)
                {
                    Assert.True(key is CompletionKeyKind.Enter or CompletionKeyKind.Tab);
                    Assert.True(hasSelection);
                }
            }
        }
    }
}
