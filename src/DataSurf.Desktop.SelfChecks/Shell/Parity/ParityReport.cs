using System.Text;

namespace DataSurf.Desktop.SelfChecks.Shell.Parity;

/// <summary>
/// PARITY 交互态取证轮次的结构化记录：实测指标落 stdout 与 <c>.detail.txt</c> 侧车文件，
/// 每行带阈值口径与判定；写文件失败只记录不打断主流程。
/// </summary>
internal sealed class ParityReport
{
    private readonly List<string> _lines = [];

    public ParityReport(string caseName, string provider, string theme)
    {
        _lines.Add($"case={caseName}");
        _lines.Add($"provider={provider}");
        _lines.Add($"theme={theme}");
        _lines.Add($"time={DateTimeOffset.Now:o}");
    }

    /// <summary>记录一条实测指标（键=值）。</summary>
    public void Record(string key, string? value) =>
        _lines.Add($"{key}={value ?? string.Empty}");

    /// <summary>记录一条测点判定：编号、结论、实测值、阈值、差异说明。</summary>
    public void Verdict(string row, string status, string measured, string threshold, string note) =>
        _lines.Add($"verdict #{row} {status} measured=[{measured}] threshold=[{threshold}] note=[{note}]");

    /// <summary>把全部明细落盘到 <paramref name="detailPath"/>；目录不存在则创建。</summary>
    public void Flush(string detailPath)
    {
        if (string.IsNullOrWhiteSpace(detailPath))
        {
            return;
        }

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
            Console.WriteLine("PARITY_DETAIL_FAIL=" + ex.GetType().Name + ":" + ex.Message);
        }
    }

    /// <summary>明细行（stdout 回传用）。</summary>
    public IReadOnlyList<string> Lines => _lines;
}
