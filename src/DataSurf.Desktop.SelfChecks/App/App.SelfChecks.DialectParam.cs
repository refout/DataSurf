using Avalonia.Controls.ApplicationLifetimes;

namespace DataSurf.Desktop.SelfChecks.App;

internal sealed partial class SelfCheckRunner
{
    /// <summary>
    /// B-DIALECT-PARAM / B-OUTPUT 无人值守检查：三方言参数改写、往返还原、
    /// 输出客户端投递 / 编辑器打开 / 重命名页签 / 转发控制台。门控 DS_UI_DIALECT=1。
    /// </summary>
    private static async Task<(bool Stop, int Failed)> RunDialectParamChecksAsync(
        ShellWindow window,
        string path,
        IClassicDesktopStyleApplicationLifetime desktop)
    {
        var failed = 0;
        if (Environment.GetEnvironmentVariable("DS_UI_DIALECT") != "1")
        {
            return (false, failed);
        }

        Console.WriteLine("DIALECT_PARAM " + window.DebugDialectParam());

        var provider = Environment.GetEnvironmentVariable("DS_PROVIDER") ?? "postgres";
        window.SetSql("select id, name from users where id = 42 and name = 'alice'");
        var rewritten = window.DialectParamForTest(provider);
        Console.WriteLine("DIALECT_PARAM_EDITOR provider=" + provider + " sql=\"" + rewritten + "\"");

        await window.OutputChannelForTestAsync(
            OutputClient.Editor,
            "select * from probe_sample where id = 1",
            "输出副本");
        await window.OutputChannelForTestAsync(OutputClient.Console, "select 1", null);
        Console.WriteLine("DIALECT_OUTPUT " + window.DebugOutputChannel());

        if (!window.DebugDialectParam().Contains("roundtrip=1", StringComparison.Ordinal))
        {
            failed = 1;
        }

        await Task.Delay(300);
        return (false, failed);
    }
}
