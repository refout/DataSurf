namespace DataSurf.Desktop.Schema.Editor.Table;

/// <summary>
/// table.structure.editor.revert：把编辑器字段恢复到最近一次加载 / 提交时的快照。
/// 只回滚界面草稿，不触碰数据库；回滚后草稿与库内现状一致。快照在加载完成与成功提交后各采一次。
/// </summary>
internal sealed partial class TableEditorWindow
{
    private TableDraft? _loadedSnapshot;

    /// <summary>采集当前草稿为基线快照；加载完成与提交成功后调用。</summary>
    private void CaptureSnapshot() => _loadedSnapshot = CloneDraft(_draft);

    /// <summary>是否存在相对快照的未提交改动（自检与确认提示共用）。</summary>
    internal bool HasChangesForDebug() => !DraftEquals(_draft, _loadedSnapshot);

    /// <summary>自检读取当前草稿列。</summary>
    internal IReadOnlyList<ColumnDraft> DraftColumnsForDebug => _draft.Columns;

    /// <summary>
    /// 撤销全部未提交改动：草稿还原到基线快照，刷新树、编辑器、预览与标题；不执行任何库语句。
    /// </summary>
    /// <returns>是否成功还原；没有快照时返回 false。</returns>
    internal bool RevertToSnapshotForDebug()
    {
        if (_loadedSnapshot is null)
        {
            return false;
        }

        RestoreDraft(_draft, _loadedSnapshot);
        _selected = new EditorNode(NodeKind.Table);
        RefreshTree();
        RefreshEditor();
        UpdatePreview();
        UpdateTitleState();
        return true;
    }

    private static TableDraft CloneDraft(TableDraft source)
    {
        var clone = new TableDraft
        {
            Schema = source.Schema,
            OriginalSchema = source.OriginalSchema,
            Name = source.Name,
            OriginalName = source.OriginalName,
            Comment = source.Comment,
            OriginalComment = source.OriginalComment,
            Persistence = source.Persistence,
            Tablespace = source.Tablespace,
            OriginalTablespace = source.OriginalTablespace,
            Owner = source.Owner,
            OriginalOwner = source.OriginalOwner,
            Options = source.Options,
        };

        foreach (var column in source.Columns)
        {
            clone.Columns.Add(new ColumnDraft
            {
                OriginalName = column.OriginalName,
                Name = column.Name,
                DataType = column.DataType,
                DefaultExpression = column.DefaultExpression,
                OriginalDefaultExpression = column.OriginalDefaultExpression,
                NotNull = column.NotNull,
                OriginalNotNull = column.OriginalNotNull,
                IdentityKind = column.IdentityKind,
                OriginalIdentityKind = column.OriginalIdentityKind,
                IdentityStart = column.IdentityStart,
                IdentityIncrement = column.IdentityIncrement,
                IdentityMin = column.IdentityMin,
                IdentityMax = column.IdentityMax,
                IdentityCache = column.IdentityCache,
                IdentityCycle = column.IdentityCycle,
                Comment = column.Comment,
                OriginalComment = column.OriginalComment,
                IsExisting = column.IsExisting,
            });
        }

        foreach (var key in source.Keys)
        {
            var draft = new KeyDraft
            {
                OriginalName = key.OriginalName,
                Name = key.Name,
                Primary = key.Primary,
                Deferrable = key.Deferrable,
                InitiallyDeferred = key.InitiallyDeferred,
                Comment = key.Comment,
                IsExisting = key.IsExisting,
                OriginalPrimary = key.OriginalPrimary,
            };
            draft.Columns.AddRange(key.Columns);
            clone.Keys.Add(draft);
        }

        foreach (var index in source.Indexes)
        {
            var draft = new IndexDraft
            {
                OriginalName = index.OriginalName,
                Name = index.Name,
                Unique = index.Unique,
                Method = index.Method,
                Where = index.Where,
                Comment = index.Comment,
                IsExisting = index.IsExisting,
            };
            draft.Columns.AddRange(index.Columns);
            clone.Indexes.Add(draft);
        }

        foreach (var foreignKey in source.ForeignKeys)
        {
            var draft = new ForeignKeyDraft
            {
                OriginalName = foreignKey.OriginalName,
                Name = foreignKey.Name,
                RefSchema = foreignKey.RefSchema,
                RefTable = foreignKey.RefTable,
                OnDelete = foreignKey.OnDelete,
                OnUpdate = foreignKey.OnUpdate,
                Comment = foreignKey.Comment,
                IsExisting = foreignKey.IsExisting,
            };
            draft.Pairs.AddRange(foreignKey.Pairs);
            clone.ForeignKeys.Add(draft);
        }

        foreach (var check in source.Checks)
        {
            clone.Checks.Add(new CheckDraft
            {
                OriginalName = check.OriginalName,
                Name = check.Name,
                Expression = check.Expression,
                Comment = check.Comment,
                IsExisting = check.IsExisting,
            });
        }

        return clone;
    }

    private static void RestoreDraft(TableDraft target, TableDraft source)
    {
        target.Schema = source.Schema;
        target.OriginalSchema = source.OriginalSchema;
        target.Name = source.Name;
        target.OriginalName = source.OriginalName;
        target.Comment = source.Comment;
        target.OriginalComment = source.OriginalComment;
        target.Persistence = source.Persistence;
        target.Tablespace = source.Tablespace;
        target.OriginalTablespace = source.OriginalTablespace;
        target.Owner = source.Owner;
        target.OriginalOwner = source.OriginalOwner;
        target.Options = source.Options;

        target.Columns.Clear();
        target.Keys.Clear();
        target.Indexes.Clear();
        target.ForeignKeys.Clear();
        target.Checks.Clear();

        foreach (var column in CloneDraft(source).Columns)
        {
            target.Columns.Add(column);
        }

        foreach (var key in CloneDraft(source).Keys)
        {
            target.Keys.Add(key);
        }

        foreach (var index in CloneDraft(source).Indexes)
        {
            target.Indexes.Add(index);
        }

        foreach (var foreignKey in CloneDraft(source).ForeignKeys)
        {
            target.ForeignKeys.Add(foreignKey);
        }

        foreach (var check in CloneDraft(source).Checks)
        {
            target.Checks.Add(check);
        }
    }

    private static bool DraftEquals(TableDraft? left, TableDraft? right)
    {
        if (left is null || right is null)
        {
            return left is null && right is null;
        }

        if (!left.Name.Equals(right.Name, StringComparison.Ordinal)
            || !left.Comment.Equals(right.Comment, StringComparison.Ordinal)
            || left.Columns.Count != right.Columns.Count
            || left.Keys.Count != right.Keys.Count
            || left.Indexes.Count != right.Indexes.Count
            || left.ForeignKeys.Count != right.ForeignKeys.Count
            || left.Checks.Count != right.Checks.Count)
        {
            return false;
        }

        for (var i = 0; i < left.Columns.Count; i++)
        {
            var a = left.Columns[i];
            var b = right.Columns[i];
            if (!a.Name.Equals(b.Name, StringComparison.Ordinal)
                || !a.DataType.Equals(b.DataType, StringComparison.Ordinal)
                || a.NotNull != b.NotNull)
            {
                return false;
            }
        }

        return true;
    }
}
