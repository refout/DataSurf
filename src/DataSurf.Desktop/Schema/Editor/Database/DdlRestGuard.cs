namespace DataSurf.Desktop.Schema.Editor.Database;
/// <summary>
/// 跨数据源动作的前置校验。单连接下给明确的中文提示，
/// 而不是拼出跨库 SQL 再到执行期抛错；多数据源时只提示限定口径。
/// </summary>
internal static class CrossSourceGuard
{
    /// <summary>单数据源提示文案：自检与菜单状态都回读这一句。</summary>
    public const string SingleSourceNotice =
        "跨数据源联表需要至少两个已打开的数据源；当前只连着一个，无法跨库关联，请先在结构树连接第二个数据源。";

    /// <summary>按当前已打开的数据源数量给出提示；count 小于等于 1 走单源分支。</summary>
    public static string Describe(int openSessionCount)
    {
        if (openSessionCount <= 1)
        {
            return SingleSourceNotice;
        }

        return "已识别 " + openSessionCount + " 个数据源；跨库联表需按 数据源.模式.表 限定，当前方言不自动跨库 JOIN。";
    }
}
