using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using DataSurf.Abstractions;
using DataSurf.Desktop.Connections.Dialog.SshConfig;

namespace DataSurf.Desktop.SelfChecks.Connections;

/// <summary>
/// P4-2 数据源管理弹窗无人值守自检（门控 DS_UI_DLG2=1）。
/// 覆盖：五分页字段存在性、驱动只读行、SSH/SSL 开关、Test Connection 成功/失败回显、
/// Advanced 属性表往返。输出 DLG2 step=&lt;name&gt; ok=&lt;0/1&gt;，末行 DLG2 total=N pass=M。
/// </summary>
internal static class Dlg2SelfCheck
{
    public static async Task RunAsync(ShellWindow window)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        var steps = new List<(string Name, int Ok, string Detail)>();

        var providers = DataSurf.Desktop.App.Host?.Providers ?? Array.Empty<ProviderDescriptor>();
        var themeEnv = Environment.GetEnvironmentVariable("DS_THEME");
        if (!string.IsNullOrWhiteSpace(themeEnv))
        {
            ThemeManager.Apply(!themeEnv.Equals("light", StringComparison.OrdinalIgnoreCase));
        }

        ConnectDialog? dialog = null;
        try
        {
            var shotPath = Environment.GetEnvironmentVariable("DS_UI_DLG2_SHOT");
            var state = Environment.GetEnvironmentVariable("DS_UI_DLG2_STATE") ?? string.Empty;

            // 独立分支：渲染「SSH 配置」编辑器对话框（不进主对话框流程）。
            if (state.Equals("ssh-editor", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(shotPath))
            {
                var sample = new SshConfigEntry(
                    SshConfigEntry.NewId(),
                    "134.175.191.223",
                    22,
                    "ubuntu",
                    Password: "jump-pw",
                    Proxy: new ProxyOptions(ProxyKind.HttpConnect, "proxy.local", 8080, "pu", "pp"));
                var editor = new SshConfigDialog(sample);
                await CaptureEditorAsync(editor, shotPath);
                Console.WriteLine("SHOT=" + shotPath + " ssh-editor");
                return;
            }

            var initialProvider = Environment.GetEnvironmentVariable("DS_UI_DLG2_PROVIDER") ?? "postgres";
            var schemaNames = (Environment.GetEnvironmentVariable("DS_SCHEMAS") ?? string.Empty)
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            dialog = new ConnectDialog(providers, initialProvider, null, null, null, null,
                schemaNames, null, true, null, null, null);
            dialog.Show();

            // 1. 打开：五分页骨架在位。
            steps.Add(Step("open", dialog.PageCountForTest == 5, "pages=" + dialog.PageCountForTest));

            // 2. General：认证方式（SQLite 无）/ 驱动行 / 颜色。
            var general = dialog.PageHostForTest(0);
            var sqlite = initialProvider.Equals("sqlite", StringComparison.OrdinalIgnoreCase);
            steps.Add(Step("general",
                HasLabel(general, "类型") && HasLabel(general, "名称")
                                          && (sqlite || HasLabel(general, "认证方式"))
                                          && HasLabel(general, "颜色"),
                "general fields"));

            // 3. Options：启动脚本 / 内省范围 / 空闲断开。
            var options = dialog.PageHostForTest(1);
            steps.Add(Step("options",
                options is not null && dialog.StartupScriptField != null
                                     && dialog.IntrospectionField != null
                                     && dialog.IdleDisconnectField != null,
                "options fields"));

            // 4. SSH/SSL：SSH/SSL 勾选框在位；勾选后对应面板可用。
            var security = dialog.PageHostForTest(2);
            steps.Add(Step("security",
                security is not null && dialog.UseSshForTest != null && dialog.UseSslForTest != null,
                "security controls"));
            dialog.EnableTransportGroups();
            steps.Add(Step("transport", dialog.SshPanelEnabledForTest && dialog.SslPanelEnabledForTest,
                "panels enabled"));
            dialog.CollapseTransportForTest();

            // 5. Schemas：树状宿主在位。
            var schemas = dialog.PageHostForTest(3);
            steps.Add(Step("schemas", schemas is not null, "schema host"));

            // 6. Advanced：属性表 + VM options。
            var advanced = dialog.PageHostForTest(4);
            dialog.AddPropertyRowForTest("dialect", "probe");
            var properties = dialog.PropertiesForTest();
            steps.Add(Step("advanced",
                dialog.VmOptionsForTest != null && properties.TryGetValue("dialect", out var dialect) && dialect == "probe",
                "properties=" + properties.Count));

            // 7. 驱动只读行：格式「名称 版本」或只显示驱动名；不出现硬编码“未提供/未知”。
            var driver = dialog.DriverRowTextForTest ?? string.Empty;
            var driverOk = driver.StartsWith("驱动：", StringComparison.Ordinal)
                           && !driver.Contains("未提供", StringComparison.Ordinal)
                           && !driver.Contains("未知", StringComparison.Ordinal)
                           && driver.Length > 6;
            steps.Add(Step("driver", driverOk, driver));

            // 8. 草稿往返：默认认证方式落进 profile；属性表随 profile 带出。
            var profile = dialog.ProfileForTest();
            steps.Add(Step("roundtrip",
                profile is not null && profile.AuthMethod == "password"
                                    && profile.Properties is { Count: > 0 },
                "auth=" + profile?.AuthMethod + " props=" + profile?.Properties?.Count));

            // 9. Test Connection 成功（仅当 DS_CONN 提供探针连接）。
            var connectionString = Environment.GetEnvironmentVariable("DS_CONN") ?? string.Empty;
            var provider = Environment.GetEnvironmentVariable("DS_PROVIDER") ?? "postgres";
            if (!string.IsNullOrWhiteSpace(shotPath))
            {
                await CaptureMatrixAsync(dialog, shotPath, provider, connectionString);
            }
            else if (string.IsNullOrWhiteSpace(connectionString) || DataSurf.Desktop.App.Host is null)
            {
                steps.Add(Step("probe", false, "SKIP:DS_CONN 为空或无会话宿主"));
                await CaptureAsync(dialog);
            }
            else
            {
                await FillProbeAsync(dialog, provider, connectionString);
                var success = await dialog.RunTestConnectionForTestAsync();
                steps.Add(Step("probe", success.Ok, success.Ok ? "version=" + success.Version : "error=" + success.Error));

                // 10. Test Connection 失败回显：错口令必须给出底层错误文本；SQLite 无口令概念，用不存在的目录路径触发打不开库文件的真实错误。
                dialog.RenameForTest("dlg2-fail");
                var failureProvider = Environment.GetEnvironmentVariable("DS_PROVIDER") ?? "postgres";
                var failureConn = Environment.GetEnvironmentVariable("DS_CONN") ?? string.Empty;
                PrefillFailureForTest(dialog, failureProvider, failureConn);

                var failure = await dialog.RunTestConnectionForTestAsync();
                steps.Add(Step("failure", !failure.Ok && !string.IsNullOrWhiteSpace(failure.Error),
                    failure.Ok ? "unexpected-ok" : "error=" + failure.Error));
                await CaptureAsync(dialog);
            }
        }
        catch (Exception ex)
        {
            steps.Add(Step("exception", false, ex.Message));
        }
        finally
        {
            dialog?.Close();
        }

        var total = steps.Count;
        var pass = steps.Count(step => step.Ok == 1);
        foreach (var step in steps)
        {
            Console.WriteLine("DLG2 step=" + step.Name + " ok=" + step.Ok + (step.Detail.Length > 0 ? " " + step.Detail : string.Empty));
        }

        Console.WriteLine("DLG2 total=" + total + " pass=" + pass);
    }

    private static (string Name, int Ok, string Detail) Step(string name, bool ok, string detail) =>
        (name, ok ? 1 : 0, detail);

    private static bool HasLabel(Control page, string text)
    {
        foreach (var visual in page.GetVisualDescendants())
        {
            if (visual is TextBlock block && block.Text?.Contains(text, StringComparison.OrdinalIgnoreCase) == true)
            {
                return true;
            }
        }

        return false;
    }

    private static async Task FillProbeAsync(ConnectDialog dialog, string provider, string connectionString)
    {
        var values = ParsePairs(connectionString);
        dialog.SelectProviderForTest(provider);
        var host = values.GetValueOrDefault("Host") ?? values.GetValueOrDefault("Server") ?? "10.0.0.10";
        var port = values.GetValueOrDefault("Port") ?? DefaultPort(provider);
        var database = values.GetValueOrDefault("Database") ?? "datasurf_probe";
        var user = values.GetValueOrDefault("Username") ?? values.GetValueOrDefault("User ID") ?? "sa";
        var password = values.GetValueOrDefault("Password") ?? string.Empty;
        if (provider.Equals("sqlserver", StringComparison.OrdinalIgnoreCase))
        {
            var comma = host.IndexOf(',');
            if (comma > 0)
            {
                port = host[(comma + 1)..];
                host = host[..comma];
            }
        }

        if (provider.Equals("sqlite", StringComparison.OrdinalIgnoreCase))
        {
            var file = values.GetValueOrDefault("Data Source") ?? string.Empty;
            dialog.FileField.Text = file;
            return;
        }

        dialog.PrefillProbeForTest(host, port, database, user, password);
        await Task.CompletedTask;
    }

    /// <summary>
    /// 失败帧回填：网络方言按 DS_CONN 取主机/端口/库/用户名，口令换成错误值触发真实认证失败；
    /// SQLite 无口令概念，用不存在的目录路径触发打不开库文件的错误；仅自检链路调用。
    /// </summary>
    private static void PrefillFailureForTest(ConnectDialog dialog, string provider, string connectionString)
    {
        if (provider.Equals("sqlite", StringComparison.OrdinalIgnoreCase))
        {
            dialog.SelectProviderForTest("sqlite");
            dialog.FileField.Text = @"C:\no_such_dir_xyz\x.db";
            return;
        }

        var values = ParsePairs(connectionString);

        if (provider.Equals("redis", StringComparison.OrdinalIgnoreCase))
        {
            // 探针未开口令：错口令被服务端忽略、连接可建立，复现不了认证失败；
            // 自检帧指向关闭端口，触发真实“连不上”失败（仅自检链路专用）。
            dialog.PrefillProfileForTest(new ConnectionProfile(provider, "dlg2-fail", "10.0.0.10:63999,password=wrong-password-dlg2"));
            return;
        }

        var host = values.GetValueOrDefault("Host") ?? values.GetValueOrDefault("Server") ?? "10.0.0.10";
        var port = values.GetValueOrDefault("Port") ?? DefaultPort(provider);
        // SQL Server 的 Server=host,port 口径：端口可能在主机段逗号之后。
        var serverHost = host;
        var comma = host.IndexOf(',');
        if (comma > 0)
        {
            serverHost = host[..comma];
            port = host[(comma + 1)..];
        }

        var database = values.GetValueOrDefault("Database") ?? "datasurf_probe";
        var user = values.GetValueOrDefault("Username") ?? values.GetValueOrDefault("User ID") ?? "sa";
        var failConn = provider switch
        {
            "mysql" => $"Server={serverHost};Port={port};Database={database};User ID={user};Password=wrong-password-dlg2;Connection Timeout=15",
            "sqlserver" => $"Server={serverHost},{port};Database={database};User ID={user};Password=wrong-password-dlg2;Encrypt=Optional;TrustServerCertificate=True;Connect Timeout=15",
            _ => $"Host={serverHost};Port={port};Username={user};Password=wrong-password-dlg2;Database={database};Timeout=15",
        };
        dialog.PrefillProfileForTest(new ConnectionProfile(provider, "dlg2-fail", failConn));
    }

    private static Dictionary<string, string> ParsePairs(string connectionString)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var segment in connectionString.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var pair = segment.Split('=', 2);
            if (pair.Length == 2)
            {
                result[pair[0].Trim()] = pair[1].Trim();
            }
        }

        return result;
    }

    private static string DefaultPort(string provider) => provider switch
    {
        "mysql" => "33306",
        "sqlserver" => "31433",
        "sqlite" => string.Empty,
        _ => "54321",
    };

    private static async Task CaptureAsync(ConnectDialog dialog)
    {
        var shot = Environment.GetEnvironmentVariable("DS_UI_SHOT");
        if (string.IsNullOrWhiteSpace(shot))
        {
            return;
        }

        await Task.Delay(400);
        await RenderAsync(dialog, shot, 1.0, 0);
        Console.WriteLine("SHOT=" + shot + " 1440x900 dlg2");
    }

    private static async Task CaptureMatrixAsync(ConnectDialog dialog, string shotPath, string provider, string connectionString)
    {
        var page = 0;
        if (int.TryParse(Environment.GetEnvironmentVariable("DS_UI_DLG2_PAGE"), out var parsedPage) && parsedPage is >= 0 and <= 4)
        {
            page = parsedPage;
        }

        var scale = 1.0;
        if (double.TryParse(Environment.GetEnvironmentVariable("DS_UI_DLG2_SCALE"), out var parsedScale) && parsedScale is > 0)
        {
            scale = parsedScale;
        }

        // 先切到目标页：高级页 ShowPage 会 RefreshAdvanced 重建属性表，须在状态落位之前完成。
        dialog.ShowPageForTest(page);

        var state = Environment.GetEnvironmentVariable("DS_UI_DLG2_STATE") ?? string.Empty;
        var scrollToEnd = false;
        if (state.Equals("transport", StringComparison.OrdinalIgnoreCase))
        {
            dialog.EnableTransportGroups();
        }
        else if (state.Equals("transport-sample", StringComparison.OrdinalIgnoreCase))
        {
            dialog.EnableTransportGroups();
            dialog.AddSshConfigForTest(new SshConfigEntry(
                SshConfigEntry.NewId(),
                "134.175.191.223",
                22,
                "ubuntu",
                Password: "jump-pw"));
        }
        else if (state.Equals("transport-bottom", StringComparison.OrdinalIgnoreCase))
        {
            dialog.EnableTransportGroups();
            scrollToEnd = true;
        }
        else if (state.Equals("options-bottom", StringComparison.OrdinalIgnoreCase))
        {
            scrollToEnd = true;
        }
        else if (state.Equals("options-editor", StringComparison.OrdinalIgnoreCase))
        {
            // 滚动偏移在首次布局完成后计算，状态链里不落位。
        }
        else if (state.StartsWith("hover:row", StringComparison.OrdinalIgnoreCase))
        {
            // 补一条草稿后原草稿变为未选中行，悬停取证落在未选中行上。
            dialog.AddDraftForTest();
        }
        else if (state.Equals("success", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(connectionString))
        {
            await FillProbeAsync(dialog, provider, connectionString);
            await dialog.RunTestConnectionForTestAsync();
        }
        else if (state.Equals("failure", StringComparison.OrdinalIgnoreCase))
        {
            PrefillFailureForTest(dialog, provider, connectionString);

            var failure = await dialog.RunTestConnectionForTestAsync();
            // 取证用：离屏 RTB 捕不到 Flyout 弹窗，把错误文案写到内联错误区入帧；仅自检链路调用。
            dialog.ShowInlineErrorForTest(failure.Error ?? "未知连接错误");
            Console.WriteLine("DLG2 failure error=" + failure.Error);
        }
        else if (state.StartsWith("focus:", StringComparison.OrdinalIgnoreCase))
        {
            FocusCaptureTarget(dialog, state.Substring("focus:".Length));
        }
        else if (state.StartsWith("hover:", StringComparison.OrdinalIgnoreCase))
        {
            var target = ResolveCaptureTarget(dialog, state.Substring("hover:".Length));
            if (target is not null)
            {
                ForcePseudoClass(target, ":pointerover");
            }
        }
        else if (state.StartsWith("pressed:", StringComparison.OrdinalIgnoreCase))
        {
            var target = ResolveCaptureTarget(dialog, state.Substring("pressed:".Length));
            if (target is not null)
            {
                ForcePseudoClass(target, ":pressed");
            }
        }
        else if (state.Equals("disabled-transport", StringComparison.OrdinalIgnoreCase))
        {
            dialog.CollapseTransportForTest();
        }
        else if (state.Equals("selected-advanced", StringComparison.OrdinalIgnoreCase))
        {
            dialog.SelectAdvancedRowForTest(0);
        }

        // 高级页默认选第一条有驱动说明的属性行，便于截图渲染描述区；
        // selected-advanced 由状态链自行落位，不在此覆盖。
        if (page == 4 && !state.Equals("selected-advanced", StringComparison.OrdinalIgnoreCase))
        {
            dialog.SelectFirstDocumentedPropertyForTest();
        }

        await Task.Delay(300);
        await RenderAsync(dialog, shotPath, scale, page, scrollToEnd);
        if (state.Equals("options-editor", StringComparison.OrdinalIgnoreCase))
        {
            dialog.ScrollStartupScriptIntoViewForTest();
            await RenderAsync(dialog, shotPath, scale, page, scrollToEnd);
        }

        Console.WriteLine("SHOT=" + shotPath + " dlg2 page=" + page + " scale=" + scale);
    }

    private static async Task CaptureEditorAsync(SshConfigDialog editor, string path)
    {
        var logicalWidth = editor.Width > 0 ? editor.Width : 480.0;
        var logicalHeight = editor.Height > 0 ? editor.Height : 560.0;
        var pixelWidth = (int)Math.Round(logicalWidth);
        var pixelHeight = (int)Math.Round(logicalHeight);
        editor.Show();
        await Task.Delay(200);

        editor.Measure(new Size(logicalWidth, logicalHeight));
        editor.Arrange(new Rect(0, 0, logicalWidth, logicalHeight));
        await Task.Delay(50);
        using var bitmap = new RenderTargetBitmap(new PixelSize(pixelWidth, pixelHeight), new Vector(96, 96));
        bitmap.Render(editor);
        bitmap.Save(path, PngBitmapEncoderOptions.Default);
    }

    /// <summary>自检用：按采集令牌把焦点落到目标控件（焦点环取证）。</summary>
    private static void FocusCaptureTarget(ConnectDialog dialog, string target)
    {
        var control = ResolveCaptureTarget(dialog, target);
        control?.Focus();
        Console.WriteLine("FOCUS target=" + target + " control=" + (control?.GetType().Name ?? "null"));
    }

    /// <summary>自检用：按名称解析对话框内的取证目标控件。</summary>
    private static Control? ResolveCaptureTarget(ConnectDialog dialog, string target) => target switch
    {
        "ok" => dialog.OkButtonForTest,
        "cancel" => dialog.CancelButtonForTest,
        "apply" => dialog.ApplyButtonForTest,
        "name" => dialog.NameBoxForTest,
        "provider" => dialog.ProviderBoxForTest,
        "segmented" => dialog.SegmentedButtonsForTest.Count > 0 ? dialog.SegmentedButtonsForTest[0] : null,
        "icon" => dialog.GetVisualDescendants().OfType<Button>().FirstOrDefault(button => button.Content is not string),
        "link" => dialog.LinkButtonsForTest.FirstOrDefault(),
        "row" => dialog.DraftRowsForTest().FirstOrDefault(row => row.Tag is DataSourceDraft),
        "rail-tool" => dialog.RailToolButtonsForTest.FirstOrDefault(),
        "rail-entry" => dialog.RailEntryButtonsForTest.FirstOrDefault(),
        "url" => dialog.UrlExpandButtonForTest,
        _ => null,
    };

    /// <summary>
    /// 自检用：经反射把伪类加到目标控件上，强制渲染悬停/按下视觉态。
    /// 仅在 DS_UI_DLG2 采集分支调用；正常启动路径不读取、不调用本方法。
    /// </summary>
    private static void ForcePseudoClass(Control control, string pseudoClass)
    {
        try
        {
            var property = control.GetType().GetProperty(
                "PseudoClasses",
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (property is null)
            {
                Console.WriteLine("PSEUDO no-property on " + control.GetType().Name);
                return;
            }

            var pseudoClasses = property.GetValue(control);
            if (pseudoClasses is null)
            {
                Console.WriteLine("PSEUDO null-collection on " + control.GetType().Name);
                return;
            }

            // 公开 Add/Remove 对 ':' 伪类抛归属保护；显式接口实现不校验，走接口方法信息。
            var add = typeof(IPseudoClasses).GetMethod("Add");
            var remove = typeof(IPseudoClasses).GetMethod("Remove");
            remove?.Invoke(pseudoClasses, new object[] { pseudoClass });
            add?.Invoke(pseudoClasses, new object[] { pseudoClass });
            Console.WriteLine("PSEUDO set=" + pseudoClass + " on " + control.GetType().Name +
                " collection=" + pseudoClasses.GetType().Name);
        }
        catch (Exception ex)
        {
            Console.WriteLine("PSEUDO fail=" + ex.GetType().Name + " inner=" + ex.InnerException?.Message);
        }
    }

    private static async Task RenderAsync(ConnectDialog dialog, string path, double scale, int page, bool scrollToEnd = false)
    {
        var logicalWidth = dialog.Width > 0 ? dialog.Width : 880.0;
        var logicalHeight = dialog.Height > 0 ? dialog.Height : 640.0;
        var pixelWidth = (int)Math.Round(logicalWidth * scale);
        var pixelHeight = (int)Math.Round(logicalHeight * scale);
        await Task.Delay(50);

        dialog.Measure(new Size(logicalWidth, logicalHeight));
        dialog.Arrange(new Rect(0, 0, logicalWidth, logicalHeight));
        if (scrollToEnd)
        {
            dialog.ScrollPageToEndForTest(page);
            // 滚动偏移需要再走一次布局才能落到内容定位上。
            dialog.InvalidateArrange();
            dialog.Measure(new Size(logicalWidth, logicalHeight));
            dialog.Arrange(new Rect(0, 0, logicalWidth, logicalHeight));
            await Task.Delay(50);
        }

        using var bitmap = new RenderTargetBitmap(new PixelSize(pixelWidth, pixelHeight), new Vector(96 * scale, 96 * scale));
        bitmap.Render(dialog);
        bitmap.Save(path, PngBitmapEncoderOptions.Default);
    }
}
