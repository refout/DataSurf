using System.Text;
using DataSurf.Abstractions;

namespace DataSurf.Desktop.Grid.Editing;

/// <summary>单元格文件/URL 载入结果；<see cref="Error"/> 非空表示未载入，不改动待提交值。</summary>
public sealed record CellLoadResult(object? Value, string? Error, long Size);

/// <summary>
/// 把本地文件或 URL 内容载入当前单元格：文本列解码为字符串，其余列写入二进制；
/// 带大小上限与错误提示，超出上限或读取失败时不落待提交改动。
/// </summary>
public static class CellFileLoader
{
    /// <summary>文本列上限 1 MB；二进制列上限 8 MB。</summary>
    public const long MaxTextBytes = 1024 * 1024;

    /// <summary>二进制列上限 8 MB。</summary>
    public const long MaxBlobBytes = 8 * 1024 * 1024;

    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(20) };

    /// <summary>按类型名判断该列是否按文本解码（字符、文本、CLOB、JSON、XML 列）。</summary>
    /// <param name="column">待判断的列信息，为 null 时返回 false。</param>
    /// <returns>是文本类列返回 true，否则返回 false。</returns>
    public static bool IsTextColumn(ColumnInfo? column) =>
        column?.TypeName.Contains("char", StringComparison.OrdinalIgnoreCase) == true
        || column?.TypeName.Contains("text", StringComparison.OrdinalIgnoreCase) == true
        || column?.TypeName.Contains("clob", StringComparison.OrdinalIgnoreCase) == true
        || column?.TypeName.Contains("json", StringComparison.OrdinalIgnoreCase) == true
        || column?.TypeName.Contains("xml", StringComparison.OrdinalIgnoreCase) == true;

    /// <summary>读取本地文件；按列类型决定写文本还是二进制。</summary>
    public static CellLoadResult LoadLocalFile(string path, bool asText)
    {
        if (!File.Exists(path))
        {
            return new CellLoadResult(null, "文件不存在：" + path, 0);
        }

        var info = new FileInfo(path);
        var cap = asText ? MaxTextBytes : MaxBlobBytes;
        if (info.Length > cap)
        {
            return new CellLoadResult(null, "文件 " + info.Length + " 字节，超过 " + cap + " 字节上限", info.Length);
        }

        var bytes = File.ReadAllBytes(path);
        return Build(bytes, asText, info.Length);
    }

    /// <summary>从 URL 拉取内容；非 2xx、超时或超上限都记为错误。</summary>
    public static async Task<CellLoadResult> LoadUrlAsync(string url, bool asText)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)
            || uri.Scheme is not ("http" or "https"))
        {
            return new CellLoadResult(null, "URL 必须是 http/https 绝对地址", 0);
        }

        try
        {
            using var response = await Http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead);
            if (!response.IsSuccessStatusCode)
            {
                return new CellLoadResult(null, "URL 返回 HTTP " + (int)response.StatusCode, 0);
            }

            var cap = asText ? MaxTextBytes : MaxBlobBytes;
            using var stream = await response.Content.ReadAsStreamAsync();
            var buffer = new MemoryStream();
            var copyBuffer = new byte[81920];
            int read;
            while ((read = await stream.ReadAsync(copyBuffer)) > 0)
            {
                buffer.Write(copyBuffer, 0, read);
                if (buffer.Length > cap)
                {
                    return new CellLoadResult(null, "下载内容超过 " + cap + " 字节上限", buffer.Length);
                }
            }

            return Build(buffer.ToArray(), asText, buffer.Length);
        }
        catch (HttpRequestException ex)
        {
            return new CellLoadResult(null, "URL 拉取失败：" + ex.Message, 0);
        }
        catch (TaskCanceledException)
        {
            return new CellLoadResult(null, "URL 拉取超时（20 秒）", 0);
        }
    }

    private static CellLoadResult Build(byte[] bytes, bool asText, long size)
    {
        if (!asText)
        {
            return new CellLoadResult(bytes, null, size);
        }

        try
        {
            return new CellLoadResult(Encoding.UTF8.GetString(bytes), null, size);
        }
        catch (DecoderFallbackException ex)
        {
            return new CellLoadResult(null, "UTF-8 解码失败：" + ex.Message, size);
        }
    }
}
