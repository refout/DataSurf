namespace DataSurf.Editor;

/// <summary>补全侧的一列：列名与原始类型名；类型缺失时界面只显示列名。</summary>
public sealed record EditorColumn(string Name, string? TypeName);

/// <summary>补全侧的一张表或视图；Kind 取 <c>table</c> / <c>view</c>。</summary>
public sealed record EditorTable(string Name, string Kind, IReadOnlyList<EditorColumn> Columns);
