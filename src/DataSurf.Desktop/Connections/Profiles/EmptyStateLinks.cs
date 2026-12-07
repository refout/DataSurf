namespace DataSurf.Desktop.Connections.Profiles;

/// <summary>空状态一键入口的一条定义。</summary>
/// <param name="ActionId">分诊表登记的 action id，逐条对应，不自编。</param>
/// <param name="Title">界面标题。</param>
/// <param name="Subtitle">界面副说明。</param>
/// <param name="Kind">new=新建数据源对话框；demo=打开示例库。</param>
/// <param name="Provider">关联 provider id。</param>
internal sealed record EmptyStateLink(string ActionId, string Title, string Subtitle, string Kind, string Provider);

/// <summary>空状态入口清单：顺序与分诊表 B-EMPTY-DEMO 的 5 条一致。</summary>
internal static class EmptyStateLinks
{
    public static IReadOnlyList<EmptyStateLink> All { get; } =
    [
        new(
            "DatabaseView.EmptyState.CreateDataSource.CreateMSSqlDataSource",
            "新建 SQL Server 数据源",
            "连接到本机或远程 SQL Server 实例",
            "new",
            "sqlserver"),
        new(
            "DatabaseView.EmptyState.CreateDataSource.CreatePostgresDataSource",
            "新建 PostgreSQL 数据源",
            "连接到本机或远程 PostgreSQL 实例",
            "new",
            "postgres"),
        new(
            "DatabaseView.EmptyState.CreateMySqlDemoDataSource",
            "打开 MySQL 示例库",
            "用探测参数连接 MySQL 演示数据",
            "demo",
            "mysql"),
        new(
            "DatabaseView.EmptyState.CreatePostgresDemoDataSource",
            "打开 PostgreSQL 示例库",
            "用探测参数连接 PostgreSQL 演示数据",
            "demo",
            "postgres"),
        new(
            "DatabaseView.EmptyState.CreateSqliteDemoDataSource",
            "打开 SQLite 示例库",
            "内置样例库，免服务端，一键浏览",
            "demo",
            "sqlite"),
    ];
}
