using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit.Abstractions;

namespace DataSurf.Architecture.Tests;

/// <summary>
/// 目录规模守卫（对应 docs/architecture-review.md §3.6）：单个 src 目录直接包含的 .cs 不得超过软上限 20。
/// 超标目录先登记在 <c>dirs-allowed-over-limit.txt</c> 白名单暂缓通过；拆分达标后必须移出名单，名单最终清空。
/// </summary>
public class DirectorySizeGuardTests
{
    private const int Threshold = 20;

    private readonly ITestOutputHelper _out;

    public DirectorySizeGuardTests(ITestOutputHelper output) => _out = output;

    [Fact]
    public void Directory_FileCount_UnderSoftLimit()
    {
        var whitelist = LoadWhitelist();
        var counts = DirectoryCounts();
        var failures = new List<string>();
        var allowedList = new List<string>();

        foreach (var pair in counts)
        {
            var rel = pair.Key;
            var count = pair.Value;
            if (count <= Threshold)
            {
                continue;
            }

            var isWhitelisted = whitelist.Any(w => string.Equals(w, rel, StringComparison.OrdinalIgnoreCase));
            if (isWhitelisted)
            {
                allowedList.Add(rel + "：" + count + " 个 .cs（白名单暂缓，拆分后移出）");
            }
            else
            {
                failures.Add(rel + "：" + count + " 个 .cs（软上限 " + Threshold + "）");
            }
        }

        // 白名单诚实性：条目已不存在或已降到限内，必须移出名单，不允许长期挂白。
        foreach (var entry in whitelist)
        {
            if (!counts.TryGetValue(entry, out var existing))
            {
                failures.Add("白名单条目 " + entry + " 对应目录已不存在，请移出名单");
            }
            else if (existing <= Threshold)
            {
                failures.Add("白名单条目 " + entry + " 已降至 " + existing + " 个 .cs（≤" + Threshold + "），拆分达标，请移出名单");
            }
        }

        foreach (var line in allowedList)
        {
            _out.WriteLine(line);
        }

        if (failures.Count > 0)
        {
            Assert.Fail("目录规模超标（软上限 " + Threshold + " 个 .cs/目录）。\n违规清单：\n - " + string.Join("\n - ", failures));
        }
    }

    private static IReadOnlyDictionary<string, int> DirectoryCounts()
    {
        var result = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var dir in Directory.GetDirectories(RepositoryModel.SrcDir, "*", SearchOption.AllDirectories))
        {
            var count = Directory.GetFiles(dir, "*.cs", SearchOption.TopDirectoryOnly).Length;
            if (count > 0)
            {
                var rel = Path.GetRelativePath(RepositoryModel.SrcDir, dir).Replace('\\', '/');
                result[rel] = count;
            }
        }

        return result;
    }

    private static IReadOnlyList<string> LoadWhitelist()
    {
        var path = Path.Combine(
            RepositoryModel.RepoRoot,
            "tests",
            "DataSurf.Architecture.Tests",
            "dirs-allowed-over-limit.txt");
        if (!File.Exists(path))
        {
            throw new FileNotFoundException("目录规模白名单文件缺失。", path);
        }

        return File.ReadAllLines(path)
            .Select(line => line.Trim())
            .Where(line => line.Length > 0 && !line.StartsWith('#'))
            .ToArray();
    }
}
