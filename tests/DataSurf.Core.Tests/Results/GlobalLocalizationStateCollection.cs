namespace DataSurf.Core.Tests.Results;

/// <summary>
/// 共享进程级本地化单例的测试集合。<see cref="DataSurf.Core.Localization.LocalizationService.Instance"/>
/// 是进程唯一实例，切换语言（尤其伪本地化）会改写全局状态；本集合串行执行且不与其它集合并行，
/// 避免断言固定文案的用例在别的类切到伪本地化窗口里被读成 <c>[[…]]</c>。
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class GlobalLocalizationStateCollection
{
    /// <summary>集合名。</summary>
    public const string Name = "Global localization state";
}
