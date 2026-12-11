namespace DataSurf.Core.Tests;

/// <summary>
/// 共享进程级环境变量 <c>DS_DATASURF_DATA_ROOT</c> 的测试集合。环境变量是进程唯一状态，
/// 多个用例并发读写会互相覆盖；本集合串行执行且不与其它集合并行，避免断言固定解析根的用例
/// 在别的类改写环境变量的窗口里读到被替换的临时根。
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class DataRootEnvCollection
{
    /// <summary>集合名。</summary>
    public const string Name = "Data root env";
}
