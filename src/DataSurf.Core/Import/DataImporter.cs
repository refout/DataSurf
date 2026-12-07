using System.Globalization;
using System.Text;
using System.Text.Json;
using DataSurf.Abstractions;

namespace DataSurf.Core.Import;

/// <summary>导入遇到错误后的处理方式。没有默认值，必须由调用方显式选择。</summary>
public enum ImportPolicy
{
    /// <summary>遇到错误立即中止，已写入数据随事务回滚。</summary>
    Abort,

    /// <summary>跳过出错行并记入失败清单，继续导入后续行。</summary>
    SkipAndRecord,

    /// <summary>整批放在单个事务里，出错整体回滚。</summary>
    SingleTransaction,
}

/// <summary>一列映射：源列序位到目标列；目标列为空表示跳过。</summary>
public sealed record ImportColumn(int SourceIndex, string? TargetColumn);

/// <summary>导入参数：容器、目标表、列映射、出错策略、编码与批大小。</summary>
public sealed record ImportOptions(
    string Container,
    string Table,
    IReadOnlyList<ImportColumn> Mapping,
    ImportPolicy Policy,
    Encoding Encoding,
    int BatchSize = 500,
    int TransactionRowLimit = 50_000);

/// <summary>一条导入失败记录：行号、原因与原始文本。</summary>
public sealed record ImportFailure(long RowNumber, string Message, string Raw);

/// <summary>导入结果统计：成功、跳过、失败条数与失败明细。</summary>
public sealed record ImportReport(
    long Succeeded,
    long Skipped,
    long Failed,
    IReadOnlyList<ImportFailure> Failures,
    bool Cancelled)
{
    /// <summary>把失败明细导出成 CSV 文本，便于留存排查。</summary>
    /// <returns>含表头与失败行的 CSV 字符串。</returns>
    public string ToCsv()
    {
        var builder = new StringBuilder("行号,原因,原始值\n");
        foreach (var failure in Failures)
        {
            builder.Append(failure.RowNumber).Append(',')
                .Append('"').Append(failure.Message.Replace("\"", "\"\"", StringComparison.Ordinal)).Append('"').Append(',')
                .Append('"').Append(failure.Raw.Replace("\"", "\"\"", StringComparison.Ordinal)).Append('"').Append('\n');
        }

        return builder.ToString();
    }
}

/// <summary>源文件里读到的一行：序位从 0 开始，原样保留文本。</summary>
public sealed record ImportRow(long Number, IReadOnlyList<string?> Values);

/// <summary>
/// CSV / TSV / JSON Lines 的流式读取与批量写入。读取一次只留一行，
/// 写入按批提交，进度以已提交行数为准。
/// </summary>
public static class DataImporter
{
    /// <summary>读取源文件首行的列名；JSON Lines 取首行对象的属性名。</summary>
    /// <param name="path">源文件路径。</param>
    /// <param name="encoding">文件编码。</param>
    /// <returns>列名序列。</returns>
    public static IEnumerable<string> ReadHeaders(string path, Encoding encoding)
    {
        using var reader = OpenReader(path, encoding);
        if (IsJsonLines(path))
        {
            var line = reader.ReadLine();
            if (string.IsNullOrWhiteSpace(line))
            {
                yield break;
            }

            using var document = JsonDocument.Parse(line);
            foreach (var property in document.RootElement.EnumerateObject())
            {
                yield return property.Name;
            }

            yield break;
        }

        foreach (var field in ParseCsvLine(reader.ReadLine() ?? string.Empty, DelimiterFor(path)))
        {
            yield return field;
        }
    }

    /// <summary>流式读取源文件的全部数据行；每行保留原始文本。</summary>
    /// <param name="path">源文件路径。</param>
    /// <param name="encoding">文件编码。</param>
    /// <returns>数据行序列。</returns>
    public static IEnumerable<ImportRow> ReadRows(string path, Encoding encoding)
    {
        using var reader = OpenReader(path, encoding);
        if (IsJsonLines(path))
        {
            var number = 0L;
            string? line;
            while ((line = reader.ReadLine()) is not null)
            {
                if (string.IsNullOrWhiteSpace(line))
                {
                    continue;
                }

                number++;
                using var document = JsonDocument.Parse(line);
                var values = document.RootElement.ValueKind == JsonValueKind.Object
                    ? document.RootElement.EnumerateObject().Select(static p => Format(p.Value)).ToArray()
                    : new[] { line };
                yield return new ImportRow(number, values);
            }

            yield break;
        }

        var delimiter = DelimiterFor(path);
        reader.ReadLine();
        var rowNumber = 0L;
        string? record;
        while ((record = reader.ReadLine()) is not null)
        {
            rowNumber++;
            yield return new ImportRow(rowNumber, ParseCsvLine(record, delimiter).Select(static v => (string?)v).ToArray());
        }
    }

    /// <summary>预览：按目标列类型转换，转换失败的行标出来但不写库。</summary>
    public static IReadOnlyList<(ImportRow Row, string? Error)> Preview(
        string path,
        Encoding encoding,
        IReadOnlyList<ImportColumn> mapping,
        IReadOnlyList<ColumnInfo> targetColumns,
        int limit = 100)
    {
        var byName = targetColumns.ToDictionary(column => column.Name, StringComparer.OrdinalIgnoreCase);
        var result = new List<(ImportRow, string?)>();
        foreach (var row in ReadRows(path, encoding))
        {
            if (result.Count >= limit)
            {
                break;
            }

            string? error = null;
            foreach (var column in mapping)
            {
                if (column.TargetColumn is not { } name || column.SourceIndex >= row.Values.Count)
                {
                    continue;
                }

                if (!byName.TryGetValue(name, out var target))
                {
                    error = "目标列不存在：" + name;
                    break;
                }

                if (Convert(row.Values[column.SourceIndex], target.TypeName, out var converted, out var reason) is false)
                {
                    error = name + "：" + reason + "（原始值 " + row.Values[column.SourceIndex] + "）";
                    break;
                }

                _ = converted;
            }

            result.Add((row, error));
            if (error is not null)
            {
                continue;
            }
        }

        return result;
    }

    /// <summary>按映射批量导入源文件，按所选策略处理出错行，并回报进度。</summary>
    /// <param name="session">已打开的数据库会话；只读连接拒绝导入。</param>
    /// <param name="providerId">目标方言提供者 id。</param>
    /// <param name="path">源文件路径。</param>
    /// <param name="encoding">文件编码。</param>
    /// <param name="options">导入参数与出错策略。</param>
    /// <param name="targetColumns">目标表的列信息，用于类型校验。</param>
    /// <param name="progress">导入进度回调，按已提交行数回报。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>导入结果统计。</returns>
    public static async Task<ImportReport> RunAsync(
        IDbSession session,
        string providerId,
        string path,
        Encoding encoding,
        ImportOptions options,
        IReadOnlyList<ColumnInfo> targetColumns,
        IProgress<long>? progress,
        CancellationToken cancellationToken)
    {
        if (session.ReadOnly)
        {
            throw new ProviderException(ProviderErrorKind.ReadOnlyViolation, "连接为只读，不能导入数据");
        }

        if (options.Policy == ImportPolicy.SingleTransaction && options.TransactionRowLimit <= 0)
        {
            throw new ProviderException(ProviderErrorKind.Unknown, "单事务阈值无效");
        }

        var byName = targetColumns.ToDictionary(column => column.Name, StringComparer.OrdinalIgnoreCase);
        var mapped = options.Mapping
            .Where(static column => column.TargetColumn is { Length: > 0 })
            .ToArray();
        if (mapped.Length == 0)
        {
            throw new ProviderException(ProviderErrorKind.Unknown, "没有任何列被映射");
        }

        foreach (var column in mapped)
        {
            if (!byName.TryGetValue(column.TargetColumn!, out var target))
            {
                throw new ProviderException(ProviderErrorKind.Syntax, "目标列不存在：" + column.TargetColumn);
            }

        }

        var quote = '"';
        var table = quote + options.Table.Replace("\"", "\"\"", StringComparison.Ordinal) + quote;
        if (!string.IsNullOrEmpty(options.Container))
        {
            table = quote + options.Container.Replace("\"", "\"\"", StringComparison.Ordinal) + quote + "." + table;
        }

        var columnList = string.Join(", ", mapped.Select(column => quote + column.TargetColumn!.Replace("\"", "\"\"", StringComparison.Ordinal) + quote));
        var parameterList = string.Join(", ", Enumerable.Range(0, mapped.Length).Select(index => "@p" + (index + 1)));
        var sql = "insert into " + table + " (" + columnList + ") values (" + parameterList + ")";

        var succeeded = 0L;
        var skipped = 0L;
        var failed = new List<ImportFailure>();
        var cancelled = false;
        var useTransaction = options.Policy == ImportPolicy.SingleTransaction;

        if (useTransaction)
        {
            await session.BeginAsync(cancellationToken);
        }

        try
        {
            foreach (var row in ReadRows(path, encoding))
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    cancelled = true;
                    break;
                }

                var values = new object?[mapped.Length];
                string? error = null;
                foreach (var (column, index) in mapped.Select((column, index) => (column, index)))
                {
                    if (column.SourceIndex >= row.Values.Count)
                    {
                        error = "列数不符：源行只有 " + row.Values.Count + " 列";
                        break;
                    }

                    if (!byName.TryGetValue(column.TargetColumn!, out var target))
                    {
                        error = "目标列不存在：" + column.TargetColumn;
                        break;
                    }

                    var rawValue = row.Values[column.SourceIndex];
                    if (!target.Nullable && !target.IsIdentity && string.IsNullOrEmpty(rawValue))
                    {
                        error = "列 " + target.Name + " 不允许为空";
                        break;
                    }

                    if (Convert(rawValue, target.TypeName, out var converted, out var reason) is false)
                    {
                        error = reason;
                        break;
                    }

                    values[index] = converted;
                }

                if (error is not null)
                {
                    if (options.Policy == ImportPolicy.Abort)
                    {
                        throw new ProviderException(ProviderErrorKind.Unknown, "第 " + row.Number + " 行：" + error);
                    }

                    failed.Add(new ImportFailure(row.Number, error, string.Join(",", row.Values)));
                    continue;
                }

                if (useTransaction && succeeded + skipped + failed.Count >= options.TransactionRowLimit)
                {
                    throw new ProviderException(
                        ProviderErrorKind.Unknown,
                        "数据量超过单事务阈值 " + options.TransactionRowLimit + " 行，请改用分批并在完成后提交");
                }

                try
                {
                    await session.ExecuteWithParametersAsync(sql, values, SqlParameterStyle.Named, cancellationToken);
                    succeeded++;
                    if (succeeded % Math.Max(1, options.BatchSize) == 0)
                    {
                        progress?.Report(succeeded);
                    }
                }
                catch (ProviderException ex)
                {
                    if (options.Policy == ImportPolicy.Abort || options.Policy == ImportPolicy.SingleTransaction)
                    {
                        throw new ProviderException(
                            ex.Kind,
                            "第 " + row.Number + " 行写入失败：" + ex.Message + "；已回滚整批",
                            ex);
                    }

                    failed.Add(new ImportFailure(row.Number, ex.Message, string.Join(",", row.Values)));
                    skipped++;
                }
            }

            if (useTransaction)
            {
                if (cancelled)
                {
                    await session.RollbackAsync(cancellationToken);
                }
                else
                {
                    await session.CommitAsync(cancellationToken);
                }
            }
        }
        catch
        {
            if (useTransaction)
            {
                try
                {
                    await session.RollbackAsync(CancellationToken.None);
                }
                catch (ProviderException)
                {
                    // 回滚失败不掩盖原始错误
                }
            }

            throw;
        }

        progress?.Report(succeeded);
        return new ImportReport(succeeded, skipped, failed.Count, failed, cancelled);
    }

    /// <summary>按目标列类型转换；空文本按 NULL，转换不了给出可读原因。</summary>
    public static bool Convert(string? raw, string typeName, out object? value, out string? error)
    {
        value = null;
        error = null;
        if (raw is null || raw.Length == 0 || raw.Equals("null", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var type = typeName.ToLowerInvariant();
        try
        {
            if (type.Contains("int") || type.Contains("serial"))
            {
                value = long.Parse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture);
                return true;
            }

            if (type.Contains("numeric") || type.Contains("decimal") || type.Contains("money") || type.Contains("real") || type.Contains("double"))
            {
                value = decimal.Parse(raw, NumberStyles.Number, CultureInfo.InvariantCulture);
                return true;
            }

            if (type.Contains("bool"))
            {
                if (bool.TryParse(raw, out var flag))
                {
                    value = flag;
                    return true;
                }

                if (raw is "1" or "0")
                {
                    value = raw == "1";
                    return true;
                }

                error = "无法转成布尔值";
                return false;
            }

            if (type.Contains("timestamp") || type.Contains("date") || type.Contains("time"))
            {
                value = DateTime.Parse(raw, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal);
                return true;
            }

            if (type.Contains("bytea") || type == "blob")
            {
                value = System.Convert.FromHexString(raw.StartsWith("\\x", StringComparison.Ordinal) ? raw[2..] : raw);
                return true;
            }

            value = raw;
            return true;
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException or OverflowException)
        {
            error = "无法转成 " + typeName + "：" + ex.Message;
            return false;
        }
    }

    private static string Format(JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.Null => string.Empty,
        JsonValueKind.String => element.GetString() ?? string.Empty,
        _ => element.GetRawText(),
    };

    private static StreamReader OpenReader(string path, Encoding encoding)
    {
        var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 64 * 1024, FileOptions.SequentialScan);
        return new StreamReader(stream, encoding, detectEncodingFromByteOrderMarks: true, 64 * 1024);
    }

    private static bool IsJsonLines(string path) =>
        path.EndsWith(".jsonl", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".ndjson", StringComparison.OrdinalIgnoreCase);

    private static char DelimiterFor(string path) =>
        path.EndsWith(".tsv", StringComparison.OrdinalIgnoreCase) ? '\t' : ',';

    /// <summary>最小 CSV 解析：处理引号、转义引号与引号内分隔符。</summary>
    internal static IReadOnlyList<string> ParseCsvLine(string line, char delimiter)
    {
        var fields = new List<string>();
        var builder = new StringBuilder();
        var inQuotes = false;
        for (var i = 0; i < line.Length; i++)
        {
            var ch = line[i];
            if (inQuotes)
            {
                if (ch == '"')
                {
                    if (i + 1 < line.Length && line[i + 1] == '"')
                    {
                        builder.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = false;
                    }

                    continue;
                }

                builder.Append(ch);
                continue;
            }

            if (ch == '"' && builder.Length == 0)
            {
                inQuotes = true;
                continue;
            }

            if (ch == delimiter)
            {
                fields.Add(builder.ToString());
                builder.Clear();
                continue;
            }

            builder.Append(ch);
        }

        fields.Add(builder.ToString());
        return fields;
    }
}


