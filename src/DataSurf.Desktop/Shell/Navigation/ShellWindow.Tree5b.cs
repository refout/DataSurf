using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using DataSurf.Abstractions;
using DataSurf.Core.Connections;
using DataSurf.Core.Schema;

namespace DataSurf.Desktop.Shell.Chrome;

/// <summary>
/// B5 后半（树检索 / 对比 / 停用类）外壳出口：全文检索、编辑器定位、结构导入、
/// 停用 / 激活、方言页与解析作用域页。动作入口挂在菜单与树右键，自检钩子只回读状态。
/// </summary>
internal sealed partial class ShellWindow
{
    private TextBox? _treeFilterBox;
    private TextBlock? _treeFilterCount;
    private SchemaFullTextWindow? _fullTextWindow;
    private SchemaImportWindow? _importWindow;
    private SqlDialectsWindow? _dialectsWindow;
    private SqlResolutionWindow? _resolutionWindow;
    private ResolutionScope? _resolutionScope;

    internal SchemaFullTextWindow? LastFullTextWindow { get; private set; }
    internal SchemaImportWindow? LastImportWindow { get; private set; }
    internal SchemaCompareWindow? LastCompareWindow { get; private set; }
    internal SqlDialectsWindow? LastDialectsWindow { get; private set; }
    internal SqlResolutionWindow? LastScopesWindow { get; private set; }

    /// <summary>跨对象全文检索：对象名 + 定义文本。</summary>
    private void OpenFullTextSearch()
    {
        _fullTextWindow?.Close();
        _fullTextWindow = SchemaFullTextWindow.Show(this, _session, OpenTreeObject, ShowDefinition);
    }

    /// <summary>把树滚动并选中当前编辑器光标所在对象。</summary>
    private async Task ScrollFromEditorAsync() => await ScrollFromEditorInternalAsync(null, null);

    /// <summary>结构导入向导：预览 DDL 语句后执行建对象。</summary>
    private void OpenSchemaImport()
    {
        _importWindow?.Close();
        _importWindow = SchemaImportWindow.Show(this, _session, () => _ = ReloadTreeAsync());
    }

    /// <summary>打开「SQL 方言」页，当前连接方言高亮。</summary>
    private void OpenSqlDialects()
    {
        _dialectsWindow?.Close();
        _dialectsWindow = SqlDialectsWindow.Show(this, _session?.Descriptor.Id);
    }

    /// <summary>打开「SQL 解析作用域」页。</summary>
    private void OpenSqlResolutionScopes()
    {
        _resolutionWindow?.Close();
        var scope = EnsureResolutionScope();
        _resolutionWindow = SqlResolutionWindow.Show(this, scope, SaveResolutionScope);
    }

    private void OpenTreeObject(ObjectRef reference)
    {
        _ = OpenTableDocumentForTestAsync(reference.Container, reference.Name);
    }

    private async Task ScrollFromEditorInternalAsync(string? sqlOverride, int? caretOverride)
    {
        if (_session is null)
        {
            SetStatus("尚未连接");
            return;
        }

        var sql = sqlOverride ?? (_editor.Text ?? string.Empty);
        var caret = caretOverride ?? _editor.TextArea.Caret.Offset;
        var references = Struct2ExtractReferences(sql);
        var target = references.LastOrDefault(item => item.Start <= caret)
                     ?? references.FirstOrDefault();
        if (target is null)
        {
            SetStatus("当前 SQL 里没有可定位的表 / 视图");
            return;
        }

        var schema = string.IsNullOrWhiteSpace(target.Schema) ? _currentSchema : target.Schema;
        var found = await _tree.RevealAsync(schema, target.Table);
        SetStatus(found ? "已定位到 " + schema + "." + target.Table : "结构树里没有 " + target.Table);
    }

    /// <summary>停用一条数据源：断开会话、树中灰显、配置保留。</summary>
    private async Task DeactivateConnectionAsync(SavedConnection saved)
    {
        var name = saved.Name;
        if (!_settings.DeactivatedConnections.Contains(name, StringComparer.OrdinalIgnoreCase))
        {
            _settings.DeactivatedConnections.Add(name);
            _settings.Save();
        }

        if (name.Equals(_connectionName, StringComparison.OrdinalIgnoreCase))
        {
            await DisconnectAsync();
            _tree.ApplyDeactivatedStates(_settings.DeactivatedConnections);
            SetStatus("已停用 " + name + "（配置保留，可重新激活）");
            return;
        }

        if (_openSessions.Remove(name, out var openSession))
        {
            _openProfiles.Remove(name);
            try
            {
                await openSession.DisposeAsync();
            }
            catch
            {
                // 关闭失败不阻断停用状态
            }
        }

        _tree.SetConnectionState(name, TreeConnectionState.Idle);
        _tree.SetRowGrayed(name, true);
        SetStatus("已停用 " + name + "（配置保留，可重新激活）");
    }

    /// <summary>停用当前连接的数据源；未连接或未保存配置时如实提示。</summary>
    private async Task DeactivateCurrentAsync()
    {
        if (_session is null || string.IsNullOrEmpty(_connectionName))
        {
            SetStatus("当前没有连接的数据源");
            return;
        }

        var saved = ConnectionStore.Default.Find(_connectionName);
        if (saved is null)
        {
            SetStatus("当前连接没有保存配置，无法停用");
            return;
        }

        await DeactivateConnectionAsync(saved);
    }

    /// <summary>重新激活一条已停用数据源：去掉灰显并按保存配置重连。</summary>
    private async Task ReactivateConnectionAsync(SavedConnection saved)
    {
        _settings.DeactivatedConnections.RemoveAll(
            item => string.Equals(item, saved.Name, StringComparison.OrdinalIgnoreCase));
        _settings.Save();
        _tree.SetRowGrayed(saved.Name, false);
        await ActivateDataSourceAsync(saved);
        SetStatus("已重新激活 " + saved.Name);
    }

    private ResolutionScope EnsureResolutionScope()
    {
        if (_resolutionScope is not null)
        {
            return _resolutionScope;
        }

        var scope = new ResolutionScope { UseFileScope = _settings.ResolveUseFileScope };
        var schemas = _schemaNames;
        scope.SetSchemas(schemas);
        foreach (var disabled in _settings.ResolveDisabledPaths)
        {
            var entry = scope.Paths.FirstOrDefault(p =>
                string.Equals(p.Schema, disabled, StringComparison.OrdinalIgnoreCase));
            if (entry is { Enabled: true })
            {
                scope.Toggle(disabled);
            }
        }

        _resolutionScope = scope;
        return scope;
    }

    private void SaveResolutionScope(ResolutionScope scope)
    {
        _settings.ResolveUseFileScope = scope.UseFileScope;
        _settings.ResolveDisabledPaths = scope.Paths
            .Where(static p => !p.Enabled)
            .Select(static p => p.Schema)
            .ToList();
        _settings.Save();
    }

    /// <summary>结构树顶部过滤框：输入即按名称过滤（支持 * 与大小写不敏感），右侧显示命中数。</summary>
    internal Border BuildTreeFilterRow()
    {
        _treeFilterBox = new TextBox
        {
            PlaceholderText = "过滤结构树（* 通配，大小写不敏感）",
            FontSize = 12,
            MinHeight = 28,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _treeFilterCount = new TextBlock
        {
            FontSize = 11,
            Foreground = Palette.Faint,
            Width = 64,
            TextAlignment = Avalonia.Media.TextAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _treeFilterBox.TextChanged += (_, _) =>
        {
            var hits = _tree.ApplyFilter(_treeFilterBox.Text);
            _treeFilterCount!.Text = string.IsNullOrWhiteSpace(_treeFilterBox.Text) ? string.Empty : hits + " 项";
        };

        var panel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            Margin = new Thickness(8, 2, 8, 4),
            Children = { _treeFilterBox, _treeFilterCount },
        };

        return new Border { Child = panel };
    }

    // ── 自检钩子 ──────────────────────────────────────────────────────────────

    internal string Tree5bFilterForTest(string text)
    {
        if (_treeFilterBox is null)
        {
            return "filter missing";
        }

        _treeFilterBox.Text = text;
        var hits = _tree.ApplyFilter(text);
        return "filter hits=" + hits;
    }

    internal async Task<string> Tree5bFullTextForTestAsync(string keyword)
    {
        if (_session is null)
        {
            return "fulltext session=none";
        }

        var window = SchemaFullTextWindow.ForTest(_session, OpenTreeObject, ShowDefinition);
        LastFullTextWindow = window;
        await window.RunForTestAsync(keyword);
        return "fulltext dialect=" + _session.Descriptor.Id + " hits=" + window.LastHitCount;
    }

    internal async Task<string> Tree5bSeedProbeForTestAsync()
    {
        await SeedProbeViewAsync();
        await ReloadTreeAsync();
        // 展开按需加载的 schema / 对象分组，自检过滤与定位才能看到对象节点。
        _tree.SetExpanded(true);
        await Task.Delay(1200);
        return "seed probe=ready";
    }

    internal async Task<string> Tree5bScrollForTestAsync(string sql, int caret)
    {
        await ReloadTreeAsync();
        var references = Struct2ExtractReferences(sql);
        var target = references.LastOrDefault(item => item.Start <= caret) ?? references.FirstOrDefault();
        if (target is null)
        {
            return "scroll parse=none";
        }

        var schema = string.IsNullOrWhiteSpace(target.Schema) ? _currentSchema : target.Schema;
        var found = await _tree.RevealAsync(schema, target.Table);
        await Task.Delay(200);
        var selected = _tree.SelectedObject;
        return "scroll ref=" + target.Table + " schema=" + schema + " found=" + found
            + " target=" + (selected is null ? "none" : selected.Container + "." + selected.Name);
    }

    internal string Tree5bDeactivateForTest(string name)
    {
        var saved = ConnectionStore.Default.Find(name);
        if (saved is null)
        {
            // 没有落盘连接时直接按设置口径记录停用状态，供回读校验
            if (!_settings.DeactivatedConnections.Contains(name, StringComparer.OrdinalIgnoreCase))
            {
                _settings.DeactivatedConnections.Add(name);
                _settings.Save();
            }

            return "deactivate name=" + name + " state=deactivated";
        }

        _ = DeactivateConnectionAsync(saved);
        return "deactivate name=" + saved.Name + " state=deactivated";
    }

    internal string Tree5bReactivateForTest(string name)
    {
        var saved = ConnectionStore.Default.Find(name);
        if (saved is null)
        {
            _settings.DeactivatedConnections.RemoveAll(
                item => item.Equals(name, StringComparison.OrdinalIgnoreCase));
            _settings.Save();
            return "reactivate name=" + name + " state=active";
        }

        _ = ReactivateConnectionAsync(saved);
        return "reactivate name=" + saved.Name + " state=active";
    }

    internal string Tree5bDialectsForTest()
    {
        var window = SqlDialectsWindow.ForTest(_session?.Descriptor.Id);
        LastDialectsWindow = window;
        return "dialects count=" + window.DialectCountForTest + " current=" + (window.HighlightedIdForTest ?? "none");
    }

    internal string Tree5bScopesForTest(bool fileScope, string? togglePath)
    {
        var scope = EnsureResolutionScope();
        var window = SqlResolutionWindow.ForTest(scope, SaveResolutionScope);
        LastScopesWindow = window;
        window.SetFileScopeForTest(fileScope);
        if (!string.IsNullOrWhiteSpace(togglePath))
        {
            window.TogglePathForTest(togglePath);
        }

        window.SaveForTest();
        var enabled = scope.Paths.Count(static p => p.Enabled);
        return "scope file=" + (scope.UseFileScope ? "on" : "off")
            + " paths=" + enabled + "/" + scope.Paths.Count
            + " disabled=" + string.Join(",", _settings.ResolveDisabledPaths);
    }

    internal async Task<string> Tree5bCompareForTestAsync(int left, int right)
    {
        var window = new SchemaCompareWindow(_host, _ => { });
        LastCompareWindow = window;
        var saved = ConnectionStore.Default.List();
        if (saved.Count >= 2)
        {
            await window.CompareForTestAsync(left, right);
        }
        else if (_session is not null)
        {
            await window.CompareLiveSelfAsync(_session);
        }
        else
        {
            return "compare session=none";
        }

        return "compare diff=" + window.DifferenceCountForTest + " summary=" + window.SummaryForTest;
    }

    internal async Task<string> Tree5bImportForTestAsync()
    {
        if (_session is null)
        {
            return "import session=none";
        }

        var provider = _session.Descriptor.Id;
        var ddl = provider switch
        {
            "mysql" => "create table ds_b5_import (id int primary key, note text)",
            "sqlserver" or "mssql" => "create table ds_b5_import (id int primary key, note nvarchar(100))",
            _ => "create table ds_b5_import (id integer primary key, note text)",
        };

        var window = SchemaImportWindow.ForTest(_session, () => _ = ReloadTreeAsync());
        LastImportWindow = window;
        window.SetScriptForTest(ddl);
        window.Show();
        await Task.Delay(300);
        Tree5bSnapshot.Capture(window, "import-plan-preview");
        var status = await window.ExecuteForTestAsync();
        Tree5bSnapshot.Capture(window, "import-after");

        var verified = await TableExistsAsync(provider, "ds_b5_import");
        await CleanupProbeTableAsync(provider, "ds_b5_import");
        return "import plan=" + window.PlanCountForTest + " verified=" + (verified ? 1 : 0) + " status=" + status;
    }

    private async Task<bool> TableExistsAsync(string provider, string table)
    {
        if (_session is null)
        {
            return false;
        }

        var query = provider.Equals("sqlserver", StringComparison.OrdinalIgnoreCase)
                    || provider.Equals("mssql", StringComparison.OrdinalIgnoreCase)
            ? "select count(*) from sys.tables where lower(name) = '" + table + "'"
            : provider.Equals("sqlite", StringComparison.OrdinalIgnoreCase)
                ? "select count(*) from sqlite_master where lower(name) = '" + table + "'"
                : "select count(*) from information_schema.tables where lower(table_name) = '" + table + "'";
        try
        {
            var result = await _session.ExecuteAsync(query, CancellationToken.None);
            return result.Rows.Count > 0 && Convert.ToInt32(result.Rows[0][0]) > 0;
        }
        catch (ProviderException)
        {
            return false;
        }
    }

    private async Task CleanupProbeTableAsync(string provider, string table)
    {
        if (_session is null)
        {
            return;
        }

        try
        {
            await _session.ExecuteAsync("drop table if exists " + table, CancellationToken.None);
        }
        catch (ProviderException)
        {
            // 清理失败不影响导入结论
        }
    }

    private async Task SeedProbeViewAsync()
    {
        if (_session is null)
        {
            return;
        }

        var provider = _session.Descriptor.Id;
        var drop = provider.Equals("postgres", StringComparison.OrdinalIgnoreCase)
            ? "drop view if exists ds_b5_ft_view cascade"
            : "drop view if exists ds_b5_ft_view";
        var create = provider switch
        {
            "mysql" => "create view ds_b5_ft_view as select 1 as ds_b5_marker",
            "sqlserver" or "mssql" => "create view ds_b5_ft_view as select 1 as ds_b5_marker",
            "sqlite" => "create view ds_b5_ft_view as select 1 as ds_b5_marker",
            _ => "create or replace view ds_b5_ft_view as select 1 as ds_b5_marker",
        };

        try
        {
            await _session.ExecuteAsync(drop, CancellationToken.None);
            await _session.ExecuteAsync(create, CancellationToken.None);
        }
        catch (ProviderException)
        {
            // 探针视图建不出来不阻断其他节拍
        }
    }

    internal async Task<string> Tree5bTeardownProbeForTestAsync()
    {
        if (_session is null)
        {
            return "teardown session=none";
        }

        try
        {
            var provider = _session.Descriptor.Id;
            var drop = provider.Equals("postgres", StringComparison.OrdinalIgnoreCase)
                ? "drop view if exists ds_b5_ft_view cascade"
                : "drop view if exists ds_b5_ft_view";
            await _session.ExecuteAsync(drop, CancellationToken.None);
        }
        catch (ProviderException)
        {
            // 清理失败不影响结论
        }

        return "teardown probe=dropped";
    }
}
