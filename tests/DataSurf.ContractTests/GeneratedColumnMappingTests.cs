using DataSurf.Abstractions;
using DataSurf.Providers.Postgres;
using DataSurf.Providers.Sqlite;

namespace DataSurf.ContractTests;

/// <summary>
/// 生成/计算列元数据映射的纯函数契约：不连库，直接喂目录原始值核对生成状态与存储口径。
/// 取不到元数据的路径必须回未知（null），不允许默认 false 冒充已知。
/// </summary>
public sealed class GeneratedColumnMappingTests
{
    /// <summary>
    /// PostgreSQL <c>pg_attribute.attgenerated</c>：<c>'s'</c> 为 stored generated，
    /// 空串为普通列；null 表示目录缺列或老版本降级，回未知。
    /// </summary>
    [Theory]
    [InlineData("s", true, GeneratedColumnKind.Stored)]
    [InlineData("", false, null)]
    [InlineData(null, null, null)]
    public void Postgres_MapGenerated_Attgenerated(
        string? attgenerated,
        bool? expectedGenerated,
        GeneratedColumnKind? expectedKind)
    {
        var (isGenerated, generatedKind) = PostgresCatalogMap.MapGenerated(attgenerated);

        Assert.Equal(expectedGenerated, isGenerated);
        Assert.Equal(expectedKind, generatedKind);
    }

    /// <summary>
    /// SQLite <c>pragma table_xinfo</c> 的 hidden：0 普通列，1 内部隐藏虚拟列（不是生成列），
    /// 2 虚拟生成列，3 存储生成列；hidden=1 不能误判成生成列。
    /// </summary>
    [Theory]
    [InlineData(0, false, null)]
    [InlineData(1, false, null)]
    [InlineData(2, true, GeneratedColumnKind.Virtual)]
    [InlineData(3, true, GeneratedColumnKind.Stored)]
    public void Sqlite_MapHidden_ClassifiesGenerated(
        int hidden,
        bool? expectedGenerated,
        GeneratedColumnKind? expectedKind)
    {
        var (isGenerated, generatedKind) = SqliteCatalogMap.MapHidden(hidden);

        Assert.Equal(expectedGenerated, isGenerated);
        Assert.Equal(expectedKind, generatedKind);
    }
}
