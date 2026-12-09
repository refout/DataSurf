namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// 会构造 <c>ShellWindow</c> 的用例单独成一个不并行的集合。
/// 外壳构造函数会把设置写进 <c>ResultGridView</c> / <c>SchemaTree</c> 的进程级静态口径
/// （行高、字号、缩放、时区、导出格式、分页等），若与网格/树的其它用例并行跑，
/// 别的用例读到的方框边长、行高会在中途被改掉，出现与改动无关的失败。
/// 本集合声明 DisableParallelization，保证这类用例独占运行。
/// </summary>
[CollectionDefinition(ShellWindowStaticStateCollection.Name, DisableParallelization = true)]
public sealed class ShellWindowStaticStateCollection
{
    /// <summary>集合名。</summary>
    public const string Name = "ShellWindowStaticState";
}
