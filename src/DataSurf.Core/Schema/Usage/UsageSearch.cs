using DataSurf.Abstractions;
using DataSurf.Core.Schema.Dependency;

namespace DataSurf.Core.Schema.Usage;

/// <summary>一条用法命中：落在某个数据库对象（表/视图/例程/文件）的某一行定义文本里。</summary>
public sealed record UsageHit(
    string ObjectKind,
    string ObjectSchema,
    string ObjectName,
    int Line,
    string LineText,
    IReadOnlyList<UsageTextSpan> Highlights,
    string ContextBefore,
    string ContextAfter,
    string ReferenceKind)
{
    /// <summary>命中是否落在注释行或行尾注释里。</summary>
    public bool IsComment { get; init; }

    /// <summary>命中是否落在导入 / 引用声明子句里。</summary>
    public bool IsImport { get; init; }

    /// <summary>所属对象是否数据库自动生成（索引 / 触发器 / 约束 / 带 generated 标记）。</summary>
    public bool IsGenerated { get; init; }

    /// <summary>语句读写访问口径：unknown / read / write。</summary>
    public string Access { get; init; } = "unknown";
}

/// <summary>
/// 某数据库对象的用法检索：目录依赖（视图/例程/子表引用）叠加对象定义正文扫描，
/// 命中全部来自真实系统目录与服务器定义文本，不构造假数据。SQL 只出现在本层，
/// 界面层只消费 <see cref="UsageHit"/> 列表。
/// </summary>
public static class UsageSearch
{
    /// <summary>
    /// 加载引用 <paramref name="container"/>.<paramref name="name"/> 的全部命中。
    /// </summary>
    /// <param name="session">当前会话。</param>
    /// <param name="container">目标对象所在容器（schema）。</param>
    /// <param name="name">目标对象名。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    public static async Task<IReadOnlyList<UsageHit>> LoadAsync(
        IDbSession session,
        string container,
        string name,
        CancellationToken cancellationToken)
    {
        var catalogHits = await LoadCatalogHitsAsync(session, container, name, cancellationToken);
        var definitionHits = await ScanDefinitionsAsync(session, container, name, name, cancellationToken);

        // 同一对象已有正文命中时，目录桩条目让位，避免一个对象重复出现在两个分组口径里。
        var definedObjects = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var hit in definitionHits)
        {
            definedObjects.Add(Qualified(hit.ObjectSchema, hit.ObjectName));
        }

        var merged = new List<UsageHit>(definitionHits);
        merged.AddRange(catalogHits.Where(hit =>
            !definedObjects.Contains(Qualified(hit.ObjectSchema, hit.ObjectName))));
        return merged;
    }

    private static async Task<IReadOnlyList<UsageHit>> LoadCatalogHitsAsync(
        IDbSession session,
        string container,
        string name,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<DependencyEntry> dependencies;
        try
        {
            dependencies = await SchemaDependencies.LoadAsync(session, container, name, string.Empty, cancellationToken);
        }
        catch (ProviderException)
        {
            return Array.Empty<UsageHit>();
        }

        var hits = new List<UsageHit>();
        foreach (var entry in dependencies.Where(static item => item.Direction == "引用者"))
        {
            var (schema, objectName) = SplitQualified(entry.QualifiedName);
            hits.Add(new UsageHit(
                entry.Kind,
                schema,
                objectName,
                0,
                entry.QualifiedName,
                Array.Empty<UsageTextSpan>(),
                string.Empty,
                string.Empty,
                "catalog"));
        }

        return hits;
    }

    private static async Task<IReadOnlyList<UsageHit>> ScanDefinitionsAsync(
        IDbSession session,
        string targetContainer,
        string targetName,
        string needle,
        CancellationToken cancellationToken)
    {
        var hits = new List<UsageHit>();
        IReadOnlyList<ContainerInfo> containers;
        try
        {
            containers = await session.GetContainersAsync(cancellationToken);
        }
        catch (ProviderException)
        {
            return hits;
        }

        foreach (var container in containers)
        {
            if (IsSystemSchema(container.Name))
            {
                continue;
            }

            IReadOnlyList<DbObject> objects;
            try
            {
                objects = await session.GetObjectsAsync(container.Name, cancellationToken);
            }
            catch (ProviderException)
            {
                continue;
            }

            foreach (var obj in objects)
            {
                if (obj.Schema.Equals(targetContainer, StringComparison.OrdinalIgnoreCase)
                    && obj.Name.Equals(targetName, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string? definition;
                try
                {
                    definition = await session.GetObjectDefinitionAsync(obj.Schema, obj.Name, cancellationToken);
                }
                catch (ProviderException)
                {
                    continue;
                }

                if (string.IsNullOrWhiteSpace(definition))
                {
                    continue;
                }

                var matches = UsageTextScanner.Scan(definition, needle);
                var generated = UsageClassifier.IsGeneratedObject(obj.Kind, definition);
                foreach (var match in matches)
                {
                    hits.Add(new UsageHit(
                        obj.Kind,
                        obj.Schema,
                        obj.Name,
                        match.LineNumber,
                        match.LineText,
                        match.Highlights,
                        match.ContextBefore,
                        match.ContextAfter,
                        "definition")
                    {
                        IsComment = match.IsComment,
                        IsImport = match.IsImport,
                        IsGenerated = generated,
                        Access = match.Access switch
                        {
                            UsageAccess.Read => "read",
                            UsageAccess.Write => "write",
                            _ => "unknown",
                        },
                    });
                }
            }
        }

        return hits;
    }

    private static (string Schema, string Name) SplitQualified(string qualified)
    {
        if (string.IsNullOrWhiteSpace(qualified))
        {
            return (string.Empty, string.Empty);
        }

        var dot = qualified.IndexOf('.');
        return dot < 0
            ? (string.Empty, qualified.Trim('"'))
            : (qualified[..dot].Trim('"'), qualified[(dot + 1)..].Trim('"'));
    }

    private static string Qualified(string schema, string name) =>
        schema + "." + name;

    private static bool IsSystemSchema(string schema) => schema.ToLowerInvariant() switch
    {
        "information_schema" or "pg_catalog" or "sys" or "mysql" or "performance_schema" or "sysadmin" => true,
        _ => false,
    };
}
