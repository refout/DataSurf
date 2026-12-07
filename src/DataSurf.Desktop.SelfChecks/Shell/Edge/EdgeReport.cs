using System.Text;

namespace DataSurf.Desktop.SelfChecks.Shell.Edge;

/// <summary>
/// EDGE 取证轮次的结构化记录：断言行（<c>EDGE-ASSERT</c> 回传实测值）落 stdout，
/// 带时间戳的明细写入 <c>DS_UI_EDGE_LOG</c> 指定文件；写日志失败只记录不打断主流程。
/// </summary>
internal sealed class EdgeReport
{
    private readonly Dictionary<string, string> _asserts = new(StringComparer.Ordinal);
    private readonly List<string> _lines = new();

    public EdgeReport(string caseName, string provider, string theme)
    {
        Record("case", caseName);
        Record("provider", provider);
        Record("theme", theme);
    }

    /// <summary>本轮回传断言的实测值（键 → 值）。</summary>
    public IReadOnlyDictionary<string, string> Asserts => _asserts;

    /// <summary>记录一条断言/明细；同名键以后写覆盖先写。</summary>
    public void Record(string key, string? value)
    {
        var text = value ?? string.Empty;
        _asserts[key] = text;
        _lines.Add(DateTimeOffset.Now.ToString("o") + " " + key + "=" + text);
    }

    /// <summary>
    /// 把明细行落盘到日志路径旁边的 <c>.detail.txt</c> 侧车文件；
    /// 主日志路径由采集脚本回写 JSON 报告，明细不与它互相覆盖。
    /// 路径为空或写失败时静默跳过。
    /// </summary>
    public void Flush(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        var detailPath = path.EndsWith(".log", StringComparison.OrdinalIgnoreCase)
            ? path[..^4] + ".detail.txt"
            : path + ".detail.txt";

        try
        {
            var directory = Path.GetDirectoryName(detailPath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllLines(detailPath, _lines, Encoding.UTF8);
        }
        catch (Exception ex)
        {
            Console.WriteLine("EDGE_LOG_FAIL=" + ex.GetType().Name + ":" + ex.Message);
        }
    }
}
