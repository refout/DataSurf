using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using DataSurf.Abstractions;
using DataSurf.Core.Connections;
using DataSurf.Core.Results.GridParity;
using DataSurf.Desktop.Localization;
using DataSurf.Desktop.Schema.Tree.Completion;
using DataSurf.Editor;

namespace DataSurf.Desktop.Shell.Chrome;

/// <summary>
/// B5 后半（树检索 / 对比 / 停用类）外壳出口：全文检索、编辑器定位、结构导入、
/// 停用 / 激活、方言页与解析作用域页。动作入口挂在菜单与树右键，自检钩子只回读状态。
/// </summary>
internal sealed partial class ShellWindow
{
    private FilterCompletionBox? _treeFilter;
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
        _fullTextWindow = SchemaFullTextWindow.Show(this, _session, OpenTreeObject, ShowDefinitionAsync);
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

    /// <summary>结构树顶部过滤框：输入即按名称过滤（支持 * 与大小写不敏感），右侧显示命中数；键入时给对象名 / 历史补全建议。</summary>
    internal Border BuildTreeFilterRow()
    {
        var row = BuildTreeFilterRowPanel(out var filter, out _treeFilterBox!, out _treeFilterCount!);
        _treeFilter = filter;
        _treeFilter.CompletionSource = BuildTreeFilterCandidates;
        _treeFilter.History = FilterHistoryStore.TreeFilter;
        _treeFilterBox.TextChanged += (_, _) =>
        {
            var hits = _tree.ApplyFilter(_treeFilterBox.Text);
            _treeFilterCount!.Text = string.IsNullOrWhiteSpace(_treeFilterBox.Text)
                ? string.Empty
                : Ui.T("Filter Tree Hit Count", hits);
        };
        return row;
    }

    /// <summary>
    /// 过滤框行面板：抽出静态工厂，无头测试可直接装配同一套间距与控件，
    /// 核对过滤框与树顶之间保留的垂直间距。
    /// </summary>
    internal static Border BuildTreeFilterRowPanel(out TextBox filterBox, out TextBlock countBlock)
    {
        var row = BuildTreeFilterRowPanel(out _, out filterBox, out countBlock);
        return row;
    }

    private static Border BuildTreeFilterRowPanel(out FilterCompletionBox filter, out TextBox filterBox, out TextBlock countBlock)
    {
        filter = new FilterCompletionBox(Ui.T("Filter Tree Placeholder"));
        filterBox = filter.Box;
        countBlock = new TextBlock
        {
            FontSize = 11,
            Foreground = Palette.Faint,
            Width = 64,
            TextAlignment = Avalonia.Media.TextAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
        };

        var panel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = Tokens.GroupGap,
            Margin = new Thickness(Tokens.GroupGap, Tokens.IconTextGap, Tokens.GroupGap, Tokens.IconTextGap),
            Children = { filter, countBlock },
        };

        return new Border { Child = panel };
    }

    /// <summary>
    /// 结构树过滤框补全候选：已加载对象名在前，过滤历史紧随其后；
    /// 只取树上已经加载出来的节点与本框历史，不造死数据。
    /// </summary>
    private IReadOnlyList<CompletionItem> BuildTreeFilterCandidates() =>
        TreeFilterCandidates.Build(_tree.LoadedObjects(), FilterHistoryStore.TreeFilter.Entries);

    // ── 自检钩子 ──────────────────────────────────────────────────────────────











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

}
