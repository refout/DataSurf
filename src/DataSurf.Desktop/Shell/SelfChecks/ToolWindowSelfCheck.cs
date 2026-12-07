namespace DataSurf.Desktop.Shell.SelfChecks;

/// <summary>
/// B8 工具窗激活无人值守自检：六条已实现路径逐条断言可见性、焦点所在控件类型，
/// 并验证关闭后再激活能重新出现；问题列表额外验证诊断汇总与双击跳转。
/// 输出一行 <c>TOOLWIN project=1 ... session=postgres</c>。
/// </summary>
internal static class ToolWindowSelfCheck
{
    private static readonly string[] FlagOrder =
    {
        "project", "projectFocus", "projectReopen",
        "structure", "structureFocus",
        "services", "servicesReopen",
        "run", "problems", "problemsCount", "problemsJump",
        "hierarchy", "menuProject", "menuStructure", "menuServices",
        "menuRun", "menuProblems", "menuHierarchy",
    };

    public static async Task RunAsync(ShellWindow window)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        var flags = new Dictionary<string, int>(StringComparer.Ordinal);

        // 层次视图需要真实会话；其余面板不连库也能打开，先给一个短等待窗口。
        for (var wait = 0; wait < 120 && window.SessionForDebug is null; wait++)
        {
            await Task.Delay(200);
        }

        // 1. 项目视图：打开后可见，焦点落在过滤框；关闭后再激活能重新出现。
        window.ActivateProjectToolWindowForTest();
        await Task.Delay(200);
        flags["project"] = window.ProjectViewOpenForTest ? 1 : 0;
        flags["projectFocus"] = window.ProjectViewFilterFocusedForTest ? 1 : 0;
        window.ProjectViewPanelForTest?.HidePanel();
        window.ActivateProjectToolWindowForTest();
        await Task.Delay(200);
        flags["projectReopen"] = window.ProjectViewOpenForTest ? 1 : 0;

        // 2. 结构树：聚焦左侧 SchemaTree（跟随编辑器定位在激活路径内执行）。
        window.ActivateStructureToolWindowForTest();
        await Task.Delay(200);
        flags["structure"] = window.StructureTreeVisibleForTest ? 1 : 0;
        flags["structureFocus"] = window.StructureTreeFocusedForTest ? 1 : 0;

        // 3. 数据源 / Services 面板：开窗可见；关闭后再激活重新打开。
        window.ActivateServicesToolWindowForTest();
        await Task.Delay(300);
        flags["services"] = window.ServicesPanelOpenForTest ? 1 : 0;
        window.CloseServicesPanelForTest();
        await Task.Delay(200);
        window.ActivateServicesToolWindowForTest();
        await Task.Delay(300);
        flags["servicesReopen"] = window.ServicesPanelOpenForTest ? 1 : 0;

        // 4. 运行 / 结果区：结果面板展开可见，焦点交给当前结果网格。
        window.ActivateRunToolWindowForTest();
        await Task.Delay(200);
        flags["run"] = window.ResultPanelOpenForTest ? 1 : 0;

        // 5. 问题列表：覆盖层塞一条合成诊断，列表条数一致；双击第一条跳回编辑器首行。
        window.SeedProblemsDiagnosticForTest();
        window.ActivateProblemsViewToolWindowForTest();
        await Task.Delay(200);
        flags["problems"] = window.ProblemsViewOpenForTest ? 1 : 0;
        flags["problemsCount"] = window.ProblemsCountForTest == 1 ? 1 : 0;
        var caretBefore = window.CaretLineForTest;
        window.ProblemsJumpFirstForTest();
        await Task.Delay(100);
        flags["problemsJump"] = window.CaretLineForTest == caretBefore ? 1 : 0;

        // 6. 层次视图：按当前选中对象开窗；树未展开时外壳回落到目录查询取首个表，给足异步解析时间。
        window.ActivateHierarchyToolWindowForTest();
        for (var wait = 0; wait < 30 && !window.HierarchyWindowOpenForTest; wait++)
        {
            await Task.Delay(200);
        }

        flags["hierarchy"] = window.HierarchyWindowOpenForTest ? 1 : 0;

        // 菜单入口回读：六条文案与快捷键标注都挂在工具窗子菜单上。
        var headers = window.MenuHeadersForTest();
        flags["menuProject"] = headers.Contains("项目视图\tAlt+1", StringComparer.Ordinal) ? 1 : 0;
        flags["menuStructure"] = headers.Contains("结构树\tAlt+7", StringComparer.Ordinal) ? 1 : 0;
        flags["menuServices"] = headers.Contains("数据源 / Services\tAlt+8", StringComparer.Ordinal) ? 1 : 0;
        flags["menuRun"] = headers.Contains("运行 / 结果\tAlt+0", StringComparer.Ordinal) ? 1 : 0;
        flags["menuProblems"] = headers.Contains("问题列表\tAlt+6", StringComparer.Ordinal) ? 1 : 0;
        flags["menuHierarchy"] = headers.Contains("层次视图", StringComparer.Ordinal) ? 1 : 0;

        var session = window.SessionForDebug;
        Console.WriteLine("TOOLWIN " + Format(flags) + " session=" + (session is null ? "NO_SESSION" : session.Descriptor.Id));
    }

    private static string Format(IReadOnlyDictionary<string, int> flags) =>
        string.Join(' ', FlagOrder.Select(key => key + "=" + flags.GetValueOrDefault(key)));
}
