using System.Text;
using System.Text.Json;

namespace DataSurf.Core.Audit;

/// <summary>一条审计记录。写操作前后各落一条，id 相同；界面只看最终状态与“中断”。</summary>
public sealed record AuditEntry(
    string Id,
    DateTimeOffset At,
    string Kind,
    string Connection,
    string Principal,
    string SessionId,
    string Statement,
    double ElapsedMs,
    long Affected,
    string Status,
    bool ViaAgent,
    string? Note);

/// <summary>审计写入不可用：调用方要把它当成“这次写操作不能做”。</summary>
public sealed class AuditUnavailableException : Exception
{
    /// <summary>
    /// 初始化审计不可用异常。
    /// </summary>
    /// <param name="message">面向用户的阻断原因。</param>
    /// <param name="inner">底层 IO 或权限异常，可为空。</param>
    public AuditUnavailableException(string message, Exception? inner = null)
        : base(message, inner)
    {
    }
}

/// <summary>
/// 只追加的本地审计库：写操作、审批、会话摘要各一个 JSONL 文件。
/// 不提供删除接口，界面也不做删除入口；写失败要显式抛错，不允许“没留痕但改了库”。
/// </summary>
public sealed class AuditStore
{
    private static readonly Lazy<AuditStore> DefaultStore = new(() => new AuditStore(DefaultFolder));

    private readonly string _folder;

    /// <summary>
    /// 用指定的审计目录创建存储；目录在首次写入时创建。
    /// </summary>
    /// <param name="folder">JSONL 审计文件所在目录。</param>
    public AuditStore(string folder)
    {
        _folder = folder;
    }

    /// <summary>按默认目录初始化的单例存储。</summary>
    public static AuditStore Default => DefaultStore.Value;

    /// <summary>%APPDATA%\DataSurf\audit，和连接、历史放在同一层。</summary>
    public static string DefaultFolder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "DataSurf",
        "audit");

    /// <summary>本实例 JSONL 审计文件所在目录。</summary>
    public string Folder => _folder;

    /// <summary>先落一条 pending；写不进去就抛，让调用方放弃这次写。</summary>
    public AuditEntry Begin(string kind, string connection, string sessionId, string statement, bool viaAgent, string? note = null)
    {
        var entry = new AuditEntry(
            Guid.NewGuid().ToString("N"),
            DateTimeOffset.Now,
            kind,
            connection,
            Environment.UserName,
            sessionId,
            statement,
            0,
            0,
            "pending",
            viaAgent,
            note);
        Append(entry);
        return entry;
    }

    /// <summary>
    /// 用写操作的最终结果收口对应的 pending 记录，覆盖耗时、影响行数与状态后追加落盘。
    /// </summary>
    /// <param name="pending">此前 <see cref="Begin"/> 返回的待收口记录。</param>
    /// <param name="affected">受影响行数。</param>
    /// <param name="elapsedMs">语句执行耗时（毫秒）。</param>
    /// <param name="status">最终状态，如成功、失败或中断。</param>
    /// <param name="note">补充说明；为空时保留 pending 记录上原有的备注。</param>
    public void Complete(AuditEntry pending, long affected, double elapsedMs, string status, string? note = null) =>
        Append(pending with
        {
            At = DateTimeOffset.Now,
            Affected = affected,
            ElapsedMs = elapsedMs,
            Status = status,
            Note = note ?? pending.Note,
        });

    /// <summary>把一条记录原样追加到对应分类的 JSONL 文件；写入失败时抛 <see cref="AuditUnavailableException"/>。</summary>
    /// <param name="entry">要落盘的审计记录。</param>
    public void Append(AuditEntry entry)
    {
        try
        {
            Directory.CreateDirectory(_folder);
            var path = Path.Combine(_folder, FileName(entry.Kind));
            using var stream = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.Read);
            using var writer = new Utf8JsonWriter(stream);
            writer.WriteStartObject();
            writer.WriteString("id", entry.Id);
            writer.WriteString("at", entry.At.ToString("O"));
            writer.WriteString("kind", entry.Kind);
            writer.WriteString("connection", entry.Connection);
            writer.WriteString("principal", entry.Principal);
            writer.WriteString("session", entry.SessionId);
            writer.WriteString("statement", entry.Statement);
            writer.WriteNumber("elapsedMs", Math.Round(entry.ElapsedMs, 2));
            writer.WriteNumber("affected", entry.Affected);
            writer.WriteString("status", entry.Status);
            writer.WriteBoolean("viaAgent", entry.ViaAgent);
            if (entry.Note is { Length: > 0 })
            {
                writer.WriteString("note", entry.Note);
            }

            writer.WriteEndObject();
            writer.Flush();
            stream.WriteByte((byte)'\n');
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new AuditUnavailableException("审计无法写入，本次操作已阻断：" + ex.Message, ex);
        }
    }

    /// <summary>按时间倒序读取，最多取 <paramref name="max"/> 条；坏行跳过，不让一条脏数据拖垮整页。</summary>
    /// <param name="kind">审计分类。</param>
    /// <param name="max">最多返回的条数，默认 500 条。</param>
    public IReadOnlyList<AuditEntry> Read(string kind = "write", int max = 500)
    {
        var path = Path.Combine(_folder, FileName(kind));
        if (!File.Exists(path))
        {
            return Array.Empty<AuditEntry>();
        }

        var entries = new List<AuditEntry>();
        foreach (var line in File.ReadLines(path))
        {
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            try
            {
                using var document = JsonDocument.Parse(line);
                var root = document.RootElement;
                entries.Add(new AuditEntry(
                    GetString(root, "id"),
                    DateTimeOffset.TryParse(GetString(root, "at"), out var at) ? at : DateTimeOffset.MinValue,
                    GetString(root, "kind"),
                    GetString(root, "connection"),
                    GetString(root, "principal"),
                    GetString(root, "session"),
                    GetString(root, "statement"),
                    GetNumber(root, "elapsedMs"),
                    (long)GetNumber(root, "affected"),
                    GetString(root, "status"),
                    root.TryGetProperty("viaAgent", out var viaAgent) && viaAgent.ValueKind == JsonValueKind.True,
                    root.TryGetProperty("note", out var note) ? note.GetString() : null));
            }
            catch (JsonException)
            {
                continue;
            }
        }

        // 同一 id 先有 pending 后有结果，只保留最后一条；只剩 pending 的说明中途断了
        var latest = new Dictionary<string, AuditEntry>(StringComparer.Ordinal);
        foreach (var entry in entries)
        {
            latest[entry.Id] = entry;
        }

        return latest.Values
            .OrderByDescending(static entry => entry.At)
            .Take(max)
            .ToArray();
    }

    /// <summary>导出成 CSV；导出只读，不改审计文件。</summary>
    public static string ToCsv(IEnumerable<AuditEntry> entries)
    {
        var builder = new StringBuilder();
        builder.AppendLine("time,kind,connection,principal,session,status,viaAgent,elapsedMs,affected,statement");
        foreach (var entry in entries)
        {
            builder.Append(entry.At.ToString("O")).Append(',')
                .Append(Csv(entry.Kind)).Append(',')
                .Append(Csv(entry.Connection)).Append(',')
                .Append(Csv(entry.Principal)).Append(',')
                .Append(Csv(entry.SessionId)).Append(',')
                .Append(Csv(entry.Status)).Append(',')
                .Append(entry.ViaAgent ? "true" : "false").Append(',')
                .Append(entry.ElapsedMs.ToString("F1")).Append(',')
                .Append(entry.Affected).Append(',')
                .Append(Csv(entry.Statement))
                .AppendLine();
        }

        return builder.ToString();

        static string Csv(string value) => '"' + (value ?? string.Empty).Replace("\"", "\"\"", StringComparison.Ordinal) + '"';
    }

    private static string FileName(string kind) => kind switch
    {
        "session" => "sessions.jsonl",
        "approval" => "approvals.jsonl",
        _ => "writes.jsonl",
    };

    private static string GetString(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) ? value.GetString() ?? string.Empty : string.Empty;

    private static double GetNumber(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.TryGetDouble(out var number) ? number : 0;
}
