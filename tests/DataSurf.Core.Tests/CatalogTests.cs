using DataSurf.Core.Catalog;

namespace DataSurf.Core.Tests;

public sealed class CatalogTests
{
    private static readonly CatalogItem[] Items =
    {
        new("函数", "public.st_area", "geometry → double precision", "sql · 函数"),
        new("函数", "public.now", "→ timestamp with time zone", "internal · 函数"),
        new("设置", "statement_timeout", "0 · user · integer · 默认 0", "毫秒"),
        new("排序规则", "en_US.utf8", "libc · 编码 6 · LC_COLLATE en_US.utf8", "libc"),
        new("类型", "public.ds_mood", "ds_mood · 类别 E · 枚举", "心情"),
    };

    [Fact]
    public void Empty_query_returns_everything()
    {
        Assert.Same(Items, DatabaseCatalog.Filter(Items, "  "));
    }

    [Fact]
    public void Matches_name_case_insensitively()
    {
        var found = DatabaseCatalog.Filter(Items, "ST_AREA");
        Assert.Single(found);
        Assert.Equal("public.st_area", found[0].Name);
    }

    [Fact]
    public void Matches_detail_and_extra()
    {
        Assert.Equal(2, DatabaseCatalog.Filter(Items, "函数").Count);
        Assert.Single(DatabaseCatalog.Filter(Items, "心情"));
        Assert.Single(DatabaseCatalog.Filter(Items, "timestamp"));
    }
}
