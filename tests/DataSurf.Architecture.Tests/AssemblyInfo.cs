// 架构守卫是纯静态扫描（读 csproj 与源码文本，不加载被测程序集），串行执行即可。
// 关闭程序集内并行，避免多个用例线程同时扫同一棵源码树，在内存紧张的本机上放大 CPU/内存争用；
// 此前曾出现两个守卫线程并发扫描时 testhost 长时间无响应、随后被测试运行器中止。
[assembly: CollectionBehavior(DisableTestParallelization = true)]
