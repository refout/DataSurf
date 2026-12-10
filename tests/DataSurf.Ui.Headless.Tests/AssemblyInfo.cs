// 无头 UI 用例共用 Avalonia 调度器、HeadlessFixture 会话和一批进程级静态口径
// （ResultGridView/SchemaTree 的 ZoomPercent、行高、字号等）。按测试类并行时，
// 缩放用例会把 150%/200% 写进静态值，树/网格读数用例会在中途读到 36/48 的行高，
// 产生与代码改动无关的偶发失败。这里统一关闭程序集内并行，保证读写静态口径的用例
// 串行执行；单类内部仍按 xUnit 默认串行。
[assembly: CollectionBehavior(DisableTestParallelization = true)]
