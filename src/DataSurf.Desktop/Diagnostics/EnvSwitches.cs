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
