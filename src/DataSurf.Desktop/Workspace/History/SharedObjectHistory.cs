namespace DataSurf.Desktop.Workspace.History;
/// <summary>
/// 跨窗口共用的对象导航历史：进程内一份，从对象检索或结果页跳转后，
/// 后退 / 前进在任意入口都能续上同一批落点。
/// </summary>
internal static class SharedObjectHistory
{
    private static readonly NavigationHistory InstanceValue = new();

    public static NavigationHistory Instance => InstanceValue;
}
