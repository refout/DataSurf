namespace DataSurf.Desktop.Shell.Editor;

/// <summary>
/// 一个内置输出客户端：只复用已有承载（控制台页 / 新编辑器页 / 输出日志面板），
/// 不自造外部工具或新出口。<paramref name="ActionId"/> 对应分诊表登记的动作 id。
/// </summary>
internal sealed record OutputClient(string Key, string Title, string Description, string ActionId)
{
    /// <summary>工作区控制台：当前查询编辑器页。</summary>
    public const string Console = "console";

    /// <summary>新编辑器页：独立只读查询页签。</summary>
    public const string Editor = "editor";

    /// <summary>输出面板：下方输出日志页签。</summary>
    public const string Panel = "panel";
}

/// <summary>输出客户端清单：顺序照 DataGrip “Send to” 目标排列，与分诊表 B-OUTPUT 对应。</summary>
internal static class OutputClients
{
    public static IReadOnlyList<OutputClient> All { get; } =
    [
        new(
            OutputClient.Console,
            "工作区控制台",
            "把当前查询送到查询控制台页",
            "Database.SendQueryToWorkspaceConsole"),
        new(
            OutputClient.Editor,
            "新编辑器页",
            "在独立新查询页签里打开输出内容",
            "Database.Output.OpenClientInEditor"),
        new(
            OutputClient.Panel,
            "输出面板",
            "追加到下方输出日志页签",
            "Database.Output.ChooseClient"),
    ];

    public static OutputClient? Find(string key) =>
        All.FirstOrDefault(client => string.Equals(client.Key, key, StringComparison.Ordinal));
}
