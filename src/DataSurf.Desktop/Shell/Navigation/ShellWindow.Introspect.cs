using DataSurf.Abstractions;
using DataSurf.Core;

namespace DataSurf.Desktop.Shell.Chrome;

/// <summary>
/// 内省级别与模型生命周期：级别决定下一次快照抓取的取数深度，
/// 强制加载按当前级别重抓，遗忘模型清空内存快照（下次打开对象再读库）。
/// </summary>
internal sealed partial class ShellWindow
{
    private IntrospectionLevel _introspectionLevel = IntrospectionLevel.Level3;

    /// <summary>切换内省级别；只改口径，下次取数生效。</summary>
    private void SetIntrospectionLevel(IntrospectionLevel level)
    {
        _introspectionLevel = level;
        SetStatus("内省级别：" + ModelLifecycleCommands.Describe(level));
    }

    /// <summary>DatabaseView.SetAutoIntrospectionLevelAction：内省级别设为 Auto，按方言默认策略完整取数。</summary>
    private void SetAutoIntrospectionLevelAction() => SetIntrospectionLevel(IntrospectionLevel.Auto);

    /// <summary>DatabaseView.SetInheritedIntrospectionLevelAction：内省级别设为 Inherited，从数据源级默认继承。</summary>
    private void SetInheritedIntrospectionLevelAction() => SetIntrospectionLevel(IntrospectionLevel.Inherited);

    private IntrospectionLevel ResolveInheritedDefault() =>
        SchemaSnapshot.ParseLevel(_settings.DefaultIntrospectionLevel, IntrospectionLevel.Level2);

    /// <summary>DatabaseView.ForceLoadModel：按当前级别重新抓取模型快照并重刷结构树。</summary>
    private async Task ForceLoadModelAsync()
    {
        if (_session is null)
        {
            SetStatus("尚未连接", error: true);
            return;
        }

        var container = _tree.CurrentContainer;
        try
        {
            _schema = await ModelLifecycleCommands.ReloadSnapshotAsync(
                _session,
                container,
                _introspectionLevel,
                CancellationToken.None,
                ResolveInheritedDefault());
            await ReloadTreeAsync();
            SetStatus("模型已强制加载：" + _schema.TableCount + " 表 · " + _schema.ColumnCount
                + " 列 · " + _schema.IndexCount + " 索引 / 外键");
        }
        catch (ProviderException ex)
        {
            SetStatus("模型加载失败：" + ex.Message, error: true);
        }
    }

    /// <summary>DatabaseView.ForgetModelAction：清空内存模型，不删库；下次打开对象重新读取。</summary>
    private void ForgetModelAction()
    {
        _schema = SchemaSnapshot.Empty;
        SetStatus("内存模型已遗忘；下次打开对象时重新读取");
    }

    /// <summary>打开结构树分组面板（内存态分组，重启不保留）。</summary>
    private void OpenGroupingPanel() => TreeGroupingPanel.ShowFor(this, _tree.LoadedObjects());

    /// <summary>打开内省级别与模型面板。</summary>
    private void OpenIntrospectionPanel() => IntrospectionLevelPanel.ShowFor(this, _introspectionLevel);

    internal IntrospectionLevel IntrospectionLevelForTest => _introspectionLevel;

    internal int SnapshotTableCountForTest => _schema.TableCount;

    internal int SnapshotColumnCountForTest => _schema.ColumnCount;

    internal int SnapshotIndexCountForTest => _schema.IndexCount;

    internal void SetIntrospectionLevelForTest(IntrospectionLevel level) => SetIntrospectionLevel(level);

    internal void SetAutoIntrospectionLevelForTest() => SetAutoIntrospectionLevelAction();

    internal void SetInheritedIntrospectionLevelForTest() => SetInheritedIntrospectionLevelAction();

    internal IntrospectionLevel InheritedDefaultForTest => ResolveInheritedDefault();

    internal Task ForceLoadModelForTestAsync() => ForceLoadModelAsync();

    internal void ForgetModelForTest() => ForgetModelAction();

    /// <summary>自检用：结构树本体。</summary>
    internal SchemaTree TreeForTest => _tree;

    /// <summary>自检用：树里已加载对象。</summary>
    internal IEnumerable<ObjectRef> TreeLoadedObjectsForTest() => _tree.LoadedObjects();
}
