namespace DataSurf.Desktop.Diagnostics;

/// <summary>
/// 开发期环境变量的唯一读取入口。产品界面不显示变量名：状态栏提示由 <see cref="ShowVariableHints"/> 控制，
/// 只有 Debug 构建才把变量名写给用户看。
/// </summary>
internal static class EnvSwitches
{
    /// <summary>自动连接串；未设置或空白时为 null。</summary>
    internal static string? Connection => Read("DS_CONN");

    /// <summary>自动连接使用的 provider 标识；未设置时为 null，由调用方决定缺省值。</summary>
    internal static string? ProviderId => Read("DS_PROVIDER");

    /// <summary>自动连接标记的环境名（生产/测试）；未设置时为 null。</summary>
    internal static string? EnvironmentName => Read("DS_ENV");

    /// <summary>自动连接使用的代理串；未设置时为 null。</summary>
    internal static string? Proxy => Read("DS_PROXY");

    /// <summary>无人值守主窗截图落地路径；未设置或空白时为 null。</summary>
    internal static string? UiShotPath => Read("DS_UI_SHOT");

    /// <summary>CORE-EDGE 取证用例名；未设置或空白时为 null。</summary>
    internal static string? UiEdgeCase => Read("DS_UI_EDGE_CASE");

    /// <summary>CORE-EDGE 取证截图落地路径；未设置或空白时为 null。</summary>
    internal static string? UiEdgeShot => Read("DS_UI_EDGE_SHOT");

    /// <summary>是否跳过启动后的崩溃会话恢复（自检复现用）。</summary>
    internal static bool UiSkipRecovery => Read("DS_UI_SKIP_RECOVERY") == "1";

    /// <summary>数据源编辑弹窗自检标识目标；未设置时为 null，正常走模态对话框。</summary>
    internal static string? UiConnEdit => Read("DS_UI_CONN_EDIT");

    /// <summary>文件历史窗自检截图路径；未设置或空白时为 null。</summary>
    internal static string? UiFileHistoryShot => Read("DS_UI_FHIST_SHOT");

    /// <summary>是否在文件历史自检里回滚到最早版本。</summary>
    internal static bool UiFileHistoryRestore => Read("DS_UI_FHIST_RESTORE") == "1";

    /// <summary>自检是否在选中节点后触发对象生成选择。</summary>
    internal static bool UiTreeSelect => Read("DS_UI_TREE_SELECT") == "1";

    /// <summary>是否在状态栏提示环境变量名。产品构建不暴露内部开关。</summary>
    internal static bool ShowVariableHints =>
#if DEBUG
        true;
#else
        false;
#endif

    private static string? Read(string name)
    {
        var value = System.Environment.GetEnvironmentVariable(name);
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }
}
