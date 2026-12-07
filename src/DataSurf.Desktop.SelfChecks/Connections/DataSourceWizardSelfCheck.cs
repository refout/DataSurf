using Avalonia;
using Avalonia.Media.Imaging;
using DataSurf.Abstractions;
using DataSurf.Core.Connections;

namespace DataSurf.Desktop.SelfChecks.Connections;

/// <summary>
/// 新建数据源向导无人值守自检：驱动清单、选中项、连接名校验各出 flag；
/// 真实落盘走 <see cref="DataSourceWizardPersistence"/>，再从 <see cref="ConnectionStore"/> 回读。
/// 列表模式（DS_UI_DSWIZ_LIST=1）只回读已落盘记录，用于跨进程"重启后仍在"证明。
/// 输出一行 <c>DSWIZ providers=5 picker=1 validate_ok=1 validate_dup=1 save=1 reload=1</c>，截图走 DS_UI_DSWIZ_SHOT。
/// </summary>
internal static class DataSourceWizardSelfCheck
{
    /// <summary>自检探针连接名；跨进程回读靠这个名字核对。</summary>
    internal const string ProbeName = "ds-wiz-probe";

    /// <summary>自检入口：环境变量未开启时直接返回。</summary>
    public static async Task RunAsync(ShellWindow window)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        var flags = new Dictionary<string, int>(StringComparer.Ordinal);
        var listOnly = Environment.GetEnvironmentVariable("DS_UI_DSWIZ_LIST") == "1";

        for (var wait = 0; wait < 60 && DataSurf.Desktop.App.Host is null; wait++)
        {
            await Task.Delay(200);
        }

        var host = DataSurf.Desktop.App.Host;
        if (host is null)
        {
            Console.WriteLine("DSWIZ host=NO_HOST");
            return;
        }

        var providers = NewDataSourceWizardModel.OrderProviders(host.Providers);
        flags["providers"] = providers.Count;

        var existingNames = ConnectionStore.Default.List().Select(static connection => connection.Name).ToArray();
        var wizard = NewDataSourceWizard.ForTest(providers, existingNames);
        var requestedProvider = Environment.GetEnvironmentVariable("DS_PROVIDER");
        flags["picker"] = !string.IsNullOrWhiteSpace(requestedProvider) && wizard.SelectForTest(requestedProvider) ? 1 : 0;
        flags["validate_ok"] = NewDataSourceWizardModel.ValidateName("wizard-probe-ok", existingNames) is null ? 1 : 0;
        flags["validate_dup"] = existingNames.Length > 0
            && NewDataSourceWizardModel.ValidateName(existingNames[0], existingNames) is not null ? 1 : 0;

        if (listOnly)
        {
            var reload = ConnectionStore.Default.List()
                .Any(static connection => connection.Name.Equals(ProbeName, StringComparison.Ordinal));
            flags["reload"] = reload ? 1 : 0;
            Console.WriteLine("DSWIZ " + Format(flags) + " saved=" +
                string.Join(",", ConnectionStore.Default.List().Select(static connection => connection.Name)));
            await CaptureAsync(wizard);
            return;
        }

        var providerId = string.IsNullOrWhiteSpace(requestedProvider) ? providers.First().Id : requestedProvider;
        var connString = Environment.GetEnvironmentVariable("DS_CONN") ?? string.Empty;
        if (string.IsNullOrWhiteSpace(connString))
        {
            flags["save"] = 0;
            flags["reload"] = 0;
            Console.WriteLine("DSWIZ " + Format(flags) + " save=SKIP:DS_CONN 为空，不落探针");
            await CaptureAsync(wizard);
            return;
        }

        var existing = ConnectionStore.Default.List()
            .FirstOrDefault(static connection => connection.Name.Equals(ProbeName, StringComparison.Ordinal));
        var profile = new ConnectionProfile(providerId, ProbeName, connString);
        try
        {
            var saved = DataSourceWizardPersistence.Save(profile, existing?.Id, null, null, true);
            flags["save"] = 1;
            var reload = ConnectionStore.Default.List()
                .Any(connection => connection.Id.Equals(saved.Id, StringComparison.Ordinal));
            flags["reload"] = reload ? 1 : 0;
            Console.WriteLine("DSWIZ saved=" + saved.Name + " provider=" + saved.ProviderId + " id=" + saved.Id);
        }
        catch (Exception ex)
        {
            flags["save"] = 0;
            flags["reload"] = 0;
            Console.WriteLine("DSWIZ save=FAIL:" + ex.Message);
        }

        Console.WriteLine("DSWIZ " + Format(flags) + " saved=" +
            string.Join(",", ConnectionStore.Default.List().Select(static connection => connection.Name)));
        await CaptureAsync(wizard);
    }

    private static string Format(IReadOnlyDictionary<string, int> flags)
    {
        string[] order = ["providers", "picker", "validate_ok", "validate_dup", "save", "reload"];
        return string.Join(" ", order.Select(key => key + "=" + flags.GetValueOrDefault(key)));
    }

    private static async Task CaptureAsync(NewDataSourceWizard wizard)
    {
        var shot = Environment.GetEnvironmentVariable("DS_UI_DSWIZ_SHOT");
        if (string.IsNullOrWhiteSpace(shot))
        {
            return;
        }

        wizard.Show();
        await Task.Delay(500);
        var width = (int)Math.Max(wizard.Bounds.Width, 320);
        var height = (int)Math.Max(wizard.Bounds.Height, 240);
        using var bitmap = new RenderTargetBitmap(new PixelSize(width, height), new Vector(96, 96));
        bitmap.Render(wizard);
        bitmap.Save(shot, PngBitmapEncoderOptions.Default);
        Console.WriteLine("SHOT=" + shot + " " + width + "x" + height + " wizard");
    }
}
