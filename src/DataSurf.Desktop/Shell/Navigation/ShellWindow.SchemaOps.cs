using Avalonia.Controls;
using DataSurf.Abstractions;

namespace DataSurf.Desktop.Shell.Chrome;
/// <summary>
/// 结构对象的交互式 DDL 与各类编辑器入口。
/// </summary>
internal sealed partial class ShellWindow
{
    private async Task RenameContainerAsync(IDbSession session, string container)
    {
        if (!CanEditSchema(session) || !session.Descriptor.Id.Equals("postgres", StringComparison.OrdinalIgnoreCase))
        {
            SetStatus("当前连接不支持重命名 schema", error: true);
            return;
        }

        var next = await PromptWindow.ShowAsync(this, "重命名模式", "新的模式名", container, "重命名");
        if (next is null || next.Equals(container, StringComparison.Ordinal))
        {
            return;
        }

        await ExecuteDdlAsync(
            session,
            "alter schema " + Quote(container) + " rename to " + Quote(next),
            "模式已重命名：" + container + " → " + next);
    }

    private async Task DropContainerAsync(IDbSession session, string container)
    {
        if (!CanEditSchema(session) || !session.Descriptor.Id.Equals("postgres", StringComparison.OrdinalIgnoreCase))
        {
            SetStatus("当前连接不支持删除 schema", error: true);
            return;
        }

        var confirmed = await DropConfirmWindow.ShowAsync(
            this,
            "删除模式",
            "确认删除这个模式？",
            container,
            "会连同模式里的表、视图、函数一起删除，且不能撤销。");
        if (!confirmed)
        {
            return;
        }

        await ExecuteDdlAsync(
            session,
            "drop schema " + Quote(container) + " cascade",
            "模式已删除：" + container);
    }

    private async Task DropTriggerInteractiveAsync(IDbSession session, ObjectRef reference)
    {
        if (!session.Descriptor.Id.Equals("postgres", StringComparison.OrdinalIgnoreCase))
        {
            SetStatus("当前数据源不支持触发器", error: true);
            return;
        }

        if (!CanEditSchema(session))
        {
            SetStatus("当前连接不支持删除触发器", error: true);
            return;
        }

        var result = await session.ExecuteWithParametersAsync(
            """
            select c.relname
            from pg_trigger t
            join pg_class c on c.oid = t.tgrelid
            join pg_namespace n on n.oid = c.relnamespace
            where n.nspname = @p1 and t.tgname = @p2 and not t.tgisinternal
            """,
            new object?[] { reference.Container, reference.Name },
            DataSurf.Abstractions.SqlParameterStyle.Named,
            CancellationToken.None);
        var tables = result.Rows.Select(static row => row[0]?.ToString() ?? string.Empty)
            .Where(static name => name.Length > 0)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        if (tables.Length != 1)
        {
            SetStatus(tables.Length == 0
                ? "找不到触发器：" + reference.Name
                : "存在多个同名触发器，请先在修改对话框确认表：" + reference.Name,
                error: true);
            return;
        }

        var confirmed = await DropConfirmWindow.ShowAsync(
            this,
            "删除触发器",
            "确认删除这个触发器？",
            reference.Container + "." + tables[0] + "." + reference.Name,
            "触发器会被删除，不会影响表和函数本身。");
        if (!confirmed)
        {
            return;
        }

        await ExecuteDdlAsync(
            session,
            "drop trigger " + Quote(reference.Name) + " on " + Quote(reference.Container) + "." + Quote(tables[0]),
            "触发器已删除：" + reference.Name);
    }

    private async Task CreateTriggerInteractiveAsync(string? requestedSchema = null)
    {
        var session = _session;
        if (session is null)
        {
            SetStatus("先连接一个数据源", error: true);
            return;
        }

        if (!session.Descriptor.Id.Equals("postgres", StringComparison.OrdinalIgnoreCase))
        {
            SetStatus("当前数据源不支持触发器", error: true);
            return;
        }

        if (!CanEditSchema(session))
        {
            SetStatus("当前连接不支持新建触发器", error: true);
            return;
        }

        var schema = requestedSchema ?? _tree.SelectedObject?.Container ?? _currentSchema;
        var created = await TriggerEditorWindow.ShowCreateAsync(this, session, schema, OpenSqlInConsole);
        if (!created)
        {
            return;
        }

        SetStatus("触发器已创建：" + schema);
        await ReloadTreeAsync();
    }

    private async Task ModifyTriggerInteractiveAsync(IDbSession session, ObjectRef reference)
    {
        if (!session.Descriptor.Id.Equals("postgres", StringComparison.OrdinalIgnoreCase))
        {
            SetStatus("当前数据源不支持触发器", error: true);
            return;
        }

        if (!CanEditSchema(session))
        {
            SetStatus("当前连接不支持修改触发器", error: true);
            return;
        }

        var changed = await TriggerEditorWindow.ShowModifyAsync(
            this,
            session,
            reference.Container,
            reference.Name,
            null,
            OpenSqlInConsole);
        if (!changed)
        {
            return;
        }

        SetStatus("触发器已修改：" + reference.Name);
        await ReloadTreeAsync();
    }

    private async Task CreateTypeInteractiveAsync(string? requestedSchema, string kind)
    {
        var session = _session;
        if (session is null)
        {
            SetStatus("先连接一个数据源", error: true);
            return;
        }

        if (!session.Descriptor.Id.Equals("postgres", StringComparison.OrdinalIgnoreCase) || !CanEditSchema(session))
        {
            SetStatus("当前连接不支持新建类型", error: true);
            return;
        }

        var schema = string.IsNullOrWhiteSpace(requestedSchema)
            ? _tree.SelectedObject?.Container ?? _currentSchema
            : requestedSchema;
        var created = await TypeEditorWindow.ShowCreateAsync(this, session, schema, kind, OpenSqlInConsole);
        if (!created)
        {
            return;
        }

        SetStatus("类型已创建");
        await ReloadTreeAsync();
    }

    private async Task ModifyTypeInteractiveAsync(IDbSession session, ObjectRef reference)
    {
        if (!session.Descriptor.Id.Equals("postgres", StringComparison.OrdinalIgnoreCase) || !CanEditSchema(session))
        {
            SetStatus("当前连接不支持修改类型", error: true);
            return;
        }

        var changed = await TypeEditorWindow.ShowModifyAsync(
            this,
            session,
            reference.Container,
            reference.Name,
            reference.Kind,
            OpenSqlInConsole);
        if (changed)
        {
            SetStatus("类型已修改：" + reference.Name);
            await ReloadTreeAsync();
        }
    }

    private async Task DropTypeInteractiveAsync(IDbSession session, ObjectRef reference)
    {
        if (!session.Descriptor.Id.Equals("postgres", StringComparison.OrdinalIgnoreCase) || !CanEditSchema(session))
        {
            SetStatus("当前连接不支持删除类型", error: true);
            return;
        }

        var domain = reference.Kind.Equals("domain", StringComparison.OrdinalIgnoreCase);
        var confirmed = await DropConfirmWindow.ShowAsync(
            this,
            domain ? "删除域" : "删除类型",
            "确认删除这个" + (domain ? "域" : "类型") + "？",
            reference.Container + "." + reference.Name,
            "如果列、函数或其他对象仍在使用它，PostgreSQL 会拒绝删除。");
        if (!confirmed)
        {
            return;
        }

        await ExecuteDdlAsync(
            session,
            "drop " + (domain ? "domain " : "type ") + Quote(reference.Container) + "." + Quote(reference.Name),
            (domain ? "域" : "类型") + "已删除：" + reference.Name);
    }

    private async Task ShowRoleManagerAsync(IDbSession session)
    {
        if (!session.Descriptor.Id.Equals("postgres", StringComparison.OrdinalIgnoreCase))
        {
            SetStatus("当前数据源不支持角色管理", error: true);
            return;
        }

        await RoleManagerWindow.ShowAsync(this, session);
        await ReloadTreeAsync();
    }

    private async Task CreateSchemaInteractiveAsync()
    {
        var session = _session;
        if (session is null)
        {
            SetStatus("先连接一个数据源", error: true);
            return;
        }

        if (!session.Descriptor.Id.Equals("postgres", StringComparison.OrdinalIgnoreCase) || !CanEditSchema(session))
        {
            SetStatus("当前连接不支持新建模式", error: true);
            return;
        }

        var created = await SchemaEditorWindow.ShowCreateAsync(this, session, OpenSqlInConsole);
        if (!created)
        {
            return;
        }

        SetStatus("模式已创建");
        await ReloadTreeAsync();
    }

    private async Task CreateTableInteractiveAsync(string? requestedSchema = null)
    {
        var session = _session;
        if (session is null)
        {
            SetStatus("先连接一个数据源", error: true);
            return;
        }

        if (session.Descriptor.Id.Equals("redis", StringComparison.OrdinalIgnoreCase))
        {
            SetStatus("当前数据源没有表结构", error: true);
            return;
        }

        if (!CanEditSchema(session))
        {
            SetStatus("当前连接不支持新建表", error: true);
            return;
        }

        var schema = requestedSchema ?? _tree.SelectedObject?.Container ?? _currentSchema;
        var created = await TableEditorWindow.ShowCreateAsync(
            this,
            session,
            schema,
            OpenSqlInConsole);
        if (!created)
        {
            return;
        }

        SetStatus("表已创建：" + schema);
        await ReloadTreeAsync();
        await RefreshDatabaseListAsync();
        AppendOutput("表已创建（schema " + schema + "）");
    }

    private async Task CreateDatabaseInteractiveAsync()
    {
        var session = _session;
        if (session is null)
        {
            SetStatus("先连接一个数据源", error: true);
            return;
        }

        if (!session.Descriptor.Id.Equals("postgres", StringComparison.OrdinalIgnoreCase))
        {
            SetStatus("当前数据源不支持新建数据库", error: true);
            return;
        }

        if (session.ReadOnly)
        {
            SetStatus("连接为只读，不能新建数据库", error: true);
            return;
        }

        var created = await DatabaseEditorWindow.ShowCreateAsync(this, session, OpenSqlInConsole);
        if (!created)
        {
            return;
        }

        SetStatus("数据库已创建");
        _databaseListLoaded = false;
        await RefreshDatabaseListAsync();
        AppendOutput("数据库已创建（当前连接仍停留在原库）");
    }

    private async Task ModifyDatabaseInteractiveAsync()
    {
        var session = _session;
        var profile = _profile;
        if (session is null || profile is null)
        {
            SetStatus("先连接一个数据源", error: true);
            return;
        }

        if (!session.Descriptor.Id.Equals("postgres", StringComparison.OrdinalIgnoreCase))
        {
            SetStatus("当前数据源不支持修改数据库属性", error: true);
            return;
        }

        if (session.ReadOnly)
        {
            SetStatus("连接为只读，不能修改数据库", error: true);
            return;
        }

        var database = DatabaseName(profile);
        if (string.IsNullOrWhiteSpace(database))
        {
            SetStatus("当前连接没有数据库名", error: true);
            return;
        }

        var changed = await DatabaseEditorWindow.ShowModifyAsync(this, session, database, OpenSqlInConsole);
        if (!changed)
        {
            return;
        }

        SetStatus("数据库属性已更新：" + database);
        _databaseListLoaded = false;
        await RefreshDatabaseListAsync();
        await ReloadTreeAsync();
    }

    private async Task ModifySchemaInteractiveAsync(IDbSession session, string schema)
    {
        if (!session.Descriptor.Id.Equals("postgres", StringComparison.OrdinalIgnoreCase))
        {
            SetStatus("当前数据源不支持修改模式", error: true);
            return;
        }

        if (!CanEditSchema(session))
        {
            SetStatus("当前连接不支持修改模式", error: true);
            return;
        }

        var changed = await SchemaEditorWindow.ShowModifyAsync(this, session, schema, OpenSqlInConsole);
        if (!changed)
        {
            return;
        }

        SetStatus("模式已修改：" + schema);
        await ReloadTreeAsync();
    }

    private async Task CreateRoutineInteractiveAsync(string? requestedSchema, bool procedure)
    {
        var session = _session;
        if (session is null)
        {
            SetStatus("先连接一个数据源", error: true);
            return;
        }

        if (!session.Descriptor.Id.Equals("postgres", StringComparison.OrdinalIgnoreCase))
        {
            SetStatus("当前数据源不支持函数或过程", error: true);
            return;
        }

        if (!CanEditSchema(session))
        {
            SetStatus("当前连接不支持新建函数或过程", error: true);
            return;
        }

        var schema = requestedSchema ?? _tree.SelectedObject?.Container ?? _currentSchema;
        var created = await RoutineEditorWindow.ShowCreateAsync(
            this,
            session,
            schema,
            procedure,
            OpenSqlInConsole);
        if (!created)
        {
            return;
        }

        SetStatus((procedure ? "过程已创建：" : "函数已创建：") + schema);
        await ReloadTreeAsync();
    }

    private async Task ModifyRoutineInteractiveAsync(IDbSession session, ObjectRef reference)
    {
        if (!session.Descriptor.Id.Equals("postgres", StringComparison.OrdinalIgnoreCase))
        {
            SetStatus("当前数据源不支持函数或过程", error: true);
            return;
        }

        if (!CanEditSchema(session))
        {
            SetStatus("当前连接不支持修改函数或过程", error: true);
            return;
        }

        var procedure = reference.Kind.Equals("procedure", StringComparison.OrdinalIgnoreCase);
        var changed = await RoutineEditorWindow.ShowModifyAsync(
            this,
            session,
            reference.Container,
            reference.Name,
            procedure,
            OpenSqlInConsole);
        if (!changed)
        {
            return;
        }

        SetStatus((procedure ? "过程已修改：" : "函数已修改：") + reference.Name);
        await ReloadTreeAsync();
    }

    private async Task CreateSequenceInteractiveAsync(string? requestedSchema = null)
    {
        var session = _session;
        if (session is null)
        {
            SetStatus("先连接一个数据源", error: true);
            return;
        }

        if (!session.Descriptor.Id.Equals("postgres", StringComparison.OrdinalIgnoreCase))
        {
            SetStatus("当前数据源不支持序列", error: true);
            return;
        }

        if (!CanEditSchema(session))
        {
            SetStatus("当前连接不支持新建序列", error: true);
            return;
        }

        var schema = requestedSchema ?? _tree.SelectedObject?.Container ?? _currentSchema;
        var created = await SequenceEditorWindow.ShowCreateAsync(this, session, schema, OpenSqlInConsole);
        if (!created)
        {
            return;
        }

        SetStatus("序列已创建：" + schema);
        await ReloadTreeAsync();
        AppendOutput("序列已创建（schema " + schema + "）");
    }

    private async Task ModifySequenceInteractiveAsync(IDbSession session, ObjectRef reference)
    {
        if (!session.Descriptor.Id.Equals("postgres", StringComparison.OrdinalIgnoreCase))
        {
            SetStatus("当前数据源不支持序列", error: true);
            return;
        }

        if (!CanEditSchema(session))
        {
            SetStatus("当前连接不支持修改序列", error: true);
            return;
        }

        var changed = await SequenceEditorWindow.ShowModifyAsync(
            this,
            session,
            reference.Container,
            reference.Name,
            OpenSqlInConsole);
        if (!changed)
        {
            return;
        }

        SetStatus("序列已修改：" + reference.Name);
        await ReloadTreeAsync();
    }

    private async Task CreateViewInteractiveAsync(string? requestedSchema = null)
    {
        var session = _session;
        if (session is null)
        {
            SetStatus("先连接一个数据源", error: true);
            return;
        }

        if (session.Descriptor.Id.Equals("redis", StringComparison.OrdinalIgnoreCase))
        {
            SetStatus("当前数据源没有视图", error: true);
            return;
        }

        if (!CanEditSchema(session))
        {
            SetStatus("当前连接不支持新建视图", error: true);
            return;
        }

        var schema = requestedSchema ?? _tree.SelectedObject?.Container ?? _currentSchema;
        var created = await ViewEditorWindow.ShowCreateAsync(
            this,
            session,
            schema,
            OpenSqlInConsole);
        if (!created)
        {
            return;
        }

        SetStatus("视图已创建：" + schema);
        await ReloadTreeAsync();
        AppendOutput("视图已创建（schema " + schema + "）");
    }

    private async Task ModifyViewInteractiveAsync(IDbSession session, ObjectRef reference)
    {
        if (!CanEditSchema(session))
        {
            SetStatus("当前连接不支持修改视图", error: true);
            return;
        }

        var changed = await ViewEditorWindow.ShowModifyAsync(
            this,
            session,
            reference.Container,
            reference.Name,
            OpenSqlInConsole);
        if (!changed)
        {
            return;
        }

        SetStatus("视图已修改：" + reference.Name);
        await ReloadTreeAsync();
    }

    private async Task RenameObjectAsync(IDbSession session, ObjectRef reference)
    {
        if (!CanEditSchema(session))
        {
            SetStatus("当前连接不支持修改对象", error: true);
            return;
        }

        var isView = reference.Kind.Equals("view", StringComparison.OrdinalIgnoreCase);
        if (isView && !session.Descriptor.Id.Equals("postgres", StringComparison.OrdinalIgnoreCase))
        {
            SetStatus("当前数据源不支持重命名视图", error: true);
            return;
        }

        var next = await PromptWindow.ShowAsync(
            this,
            isView ? "重命名视图" : "重命名表",
            "新名称",
            reference.Name,
            "重命名");
        if (next is null || next.Equals(reference.Name, StringComparison.Ordinal))
        {
            return;
        }

        await ExecuteDdlAsync(
            session,
            "alter " + (isView ? "view" : "table") + " " + Qualified(reference) + " rename to " + Quote(next),
            (isView ? "视图已重命名：" : "表已重命名：") + reference.Name + " → " + next);
    }

    private async Task DropObjectAsync(IDbSession session, ObjectRef reference)
    {
        if (!CanEditSchema(session))
        {
            SetStatus("当前连接不支持修改对象", error: true);
            return;
        }

        var isView = reference.Kind.Equals("view", StringComparison.OrdinalIgnoreCase);
        var isSequence = reference.Kind.Equals("sequence", StringComparison.OrdinalIgnoreCase);
        var title = isSequence ? "删除序列" : isView ? "删除视图" : "删除表";
        var question = isSequence ? "确认删除这个序列？" : isView ? "确认删除这个视图？" : "确认删除这张表？";
        var warning = isSequence
            ? "序列对象会被删除；如果仍被列的默认值引用，数据库会拒绝删除。"
            : isView
                ? "视图定义会被删除，底层表不受影响。"
                : "表里的数据和索引会一起删除，且不能撤销。";
        var confirmed = await DropConfirmWindow.ShowAsync(
            this,
            title,
            question,
            reference.Container + "." + reference.Name,
            warning);
        if (!confirmed)
        {
            return;
        }

        await ExecuteDdlAsync(
            session,
            "drop " + (isSequence ? "sequence" : isView ? "view" : "table") + " " + Qualified(reference),
            (isSequence ? "序列已删除：" : isView ? "视图已删除：" : "表已删除：") + reference.Name);
    }

    private async Task ExecuteDdlAsync(IDbSession session, string sql, string done)
    {
        try
        {
            await session.ExecuteAsync(sql, CancellationToken.None);
            SetStatus(done);
            AppendOutput(sql);
            await ReloadConnectionAsync(session);
        }
        catch (ProviderException ex)
        {
            SetStatus("执行失败：" + ex.Message, error: true);
            AppendOutput("DDL 失败：" + sql + " · " + ex.Message);
        }
    }

    /// <summary>自检：非模态打开导入窗口，返回窗口方便截图。</summary>
    internal async Task<Window?> DebugShowImportAsync(string schema, string table, string path)
    {
        if (_session is null)
        {
            return null;
        }

        var columns = await _session.GetColumnsAsync(schema, table, CancellationToken.None);
        var window = new ImportWindow(_session, schema, table, columns, path);
        window.Show(this);
        return window;
    }

    /// <summary>自检：打开结构比较窗口。</summary>
    internal Window DebugShowSchemaCompare() =>
        new SchemaCompareWindow(_host, text =>
        {
            AddQueryTab();
            _editor.Document.Replace(0, _editor.Document.TextLength, text);
        });

    /// <summary>运行自定义动作：把 {schema}/{table} 换成本次上下文，再走同一条执行管道。</summary>
    private async Task RunActionAsync(DataSurf.Core.Actions.CustomAction action, ObjectRef? reference)
    {
        var sql = action.Sql;
        if (reference is not null)
        {
            sql = sql.Replace("{schema}", reference.Container, StringComparison.OrdinalIgnoreCase)
                .Replace("{table}", reference.Name, StringComparison.OrdinalIgnoreCase);
        }

        AddQueryTab();
        _editor.Document.Replace(0, _editor.Document.TextLength, sql);
        _editor.Focus();
        SetStatus("执行动作：" + action.Name);
        await ExecuteAsync();
    }

    /// <summary>自检：打开动作管理窗口。</summary>
    internal Window DebugShowActions() =>
        new ActionsWindow(DataSurf.Core.Actions.CustomActionStore.Default, action => RunActionAsync(action, null));

    /// <summary>右键“修改表结构”：结构编辑器，提交成功后刷新树与详情。</summary>
    private async Task ShowSchemaEditorAsync(ObjectRef reference)
    {
        if (_session is null || _session.ReadOnly)
        {
            SetStatus("连接为只读，不能改结构", error: true);
            return;
        }

        try
        {
            var changed = await TableEditorWindow.ShowModifyAsync(
                this,
                _session,
                reference.Container,
                reference.Name,
                OpenSqlInConsole);
            if (changed)
            {
                await ReloadTreeAsync();
                await ShowObjectDetailAsync(reference.Container, reference.Name);
                SetStatus("结构已更新：" + reference.Name);
            }
        }
        catch (ProviderException ex)
        {
            SetStatus("打开结构编辑器失败：" + ex.Message, error: true);
        }
    }

    /// <summary>自检：渲染结构编辑器。</summary>
    internal async Task<Window?> DebugShowSchemaEditorAsync(string schema, string table)
    {
        if (_session is null)
        {
            return null;
        }

        var window = await TableEditorWindow.CreateForDebugAsync(_session, false, schema, table);
        window.Show(this);
        return window;
    }

    /// <summary>自检：新建表对话框。</summary>
    internal async Task<Window?> DebugShowCreateTableAsync(string schema)
    {
        if (_session is null)
        {
            return null;
        }

        var window = await TableEditorWindow.CreateForDebugAsync(_session, true, schema, string.Empty);
        window.Show(this);
        return window;
    }

    /// <summary>自检：触发器对话框。</summary>
    internal async Task<Window?> DebugShowTriggerEditorAsync(bool create, string schema, string trigger)
    {
        if (_session is null)
        {
            return null;
        }

        var window = TriggerEditorWindow.CreateForDebug(_session, create, schema, trigger);
        await window.InitializeForDebugAsync();
        window.Show(this);
        return window;
    }

    /// <summary>自检：模式对话框。</summary>
    internal async Task<Window?> DebugShowSchemaDialogAsync(bool create, string schema)
    {
        if (_session is null)
        {
            return null;
        }

        var window = SchemaEditorWindow.CreateForDebug(_session, create, schema);
        await window.InitializeForDebugAsync();
        window.Show(this);
        return window;
    }

    /// <summary>自检：函数/过程对话框。</summary>
    internal async Task<Window?> DebugShowRoutineEditorAsync(bool create, bool procedure, string schema, string name)
    {
        if (_session is null)
        {
            return null;
        }

        var window = RoutineEditorWindow.CreateForDebug(_session, create, procedure, schema, name);
        await window.InitializeForDebugAsync();
        window.Show(this);
        return window;
    }

    /// <summary>自检：序列对话框。</summary>
    internal async Task<Window?> DebugShowSequenceEditorAsync(bool create, string schema, string sequence)
    {
        if (_session is null)
        {
            return null;
        }

        var window = SequenceEditorWindow.CreateForDebug(_session, create, schema, sequence);
        await window.InitializeForDebugAsync();
        window.Show(this);
        return window;
    }

    /// <summary>自检：切换对象详情页签。</summary>
    internal void ShowDetailTabForDebug(string tab) => _objectPanel.ShowDetailTabForDebug(tab);

    /// <summary>自检：类型/域对话框。</summary>
    internal async Task<Window?> DebugShowTypeEditorAsync(bool create, string schema, string name, string kind)
    {
        if (_session is null)
        {
            return null;
        }

        var window = TypeEditorWindow.CreateForDebug(_session, create, schema, create ? null : name, kind);
        await window.InitializeForDebugAsync();
        window.Show(this);
        return window;
    }

    /// <summary>自检：角色编辑器。</summary>
    internal async Task<Window?> DebugShowRoleEditorAsync(bool create, string role)
    {
        if (_session is null)
        {
            return null;
        }

        var window = RoleEditorWindow.CreateForDebug(_session, create, role);
        await window.InitializeForDebugAsync();
        window.Show(this);
        return window;
    }

    /// <summary>自检：角色管理窗口。</summary>
    internal async Task<Window?> DebugShowRoleManagerAsync()
    {
        if (_session is null)
        {
            return null;
        }

        var window = RoleManagerWindow.CreateForDebug(_session);
        await window.LoadForDebugAsync();
        window.Show(this);
        return window;
    }

    /// <summary>自检：视图编辑器。</summary>
    internal async Task<Window?> DebugShowViewEditorAsync(bool create, string schema, string view)
    {
        if (_session is null)
        {
            return null;
        }

        var window = await ViewEditorWindow.CreateForDebugAsync(_session, create, schema, view);
        window.Show(this);
        return window;
    }

    /// <summary>右键“导入数据”：先取目标列，再交给导入窗口。</summary>
    private async Task ShowImportAsync(ObjectRef reference)
    {
        if (_session is null)
        {
            SetStatus("尚未连接");
            return;
        }

        if (_session.ReadOnly)
        {
            SetStatus("连接为只读，不能导入数据", error: true);
            return;
        }

        try
        {
            var columns = await _session.GetColumnsAsync(reference.Container, reference.Name, CancellationToken.None);
            var window = new ImportWindow(_session, reference.Container, reference.Name, columns);
            await window.ShowDialog(this);
            await ReloadTreeAsync();
        }
        catch (ProviderException ex)
        {
            SetStatus("导入失败：" + ex.Message, error: true);
        }
    }

    /// <summary>自检：直接打开某个表的对象详情，验证右侧面板的取数与排版。</summary>
    internal async Task ShowObjectDetailAsync(string schema, string table)
    {
        if (_session is null)
        {
            return;
        }

        _showObjectDetail.IsChecked = true;
        _objectPanel.IsVisible = true;
        var kind = _tree.LoadedObjects()
            .FirstOrDefault(o => o.Name == table && o.Container == schema)?.Kind ?? "table";
        await _objectPanel.ShowAsync(_session, schema, table, kind);
    }

    /// <summary>自检：直接切到 DDL 页，验证重建标注与动作按钮。</summary>
    internal Task DebugShowDdlAsync() => _objectPanel.ShowDdlAsync();

    /// <summary>表数据页的 DDL 按钮：打开右侧对象详情并直接切到 DDL。</summary>
    private async Task ShowTableDdlAsync(string schema, string table)
    {
        if (_session is null)
        {
            return;
        }

        _showObjectDetail.IsChecked = true;
        _objectPanel.IsVisible = true;
        await _objectPanel.ShowAsync(_session, schema, table, "table");
        await _objectPanel.ShowDdlAsync();
    }
}
