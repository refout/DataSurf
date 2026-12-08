using System.Text.Json;

namespace DataSurf.Core.Settings;

/// <summary>
/// D25 数据编辑器与查看器偏好：默认排序、追加排序修饰键、即时提交与日期时间格式模式；
/// 从主文件拆出以守住单文件 1000 行守卫。
/// </summary>
public sealed partial class UiSettings
{
    // ---- D25 ----

    /// <summary>打开表时默认是否补 ORDER BY；关闭后取数不再追加主键默认排序，用户手动排序与显式 ORDER BY 仍生效。</summary>
    public bool SortViaOrderBy { get; set; } = true;

    /// <summary>按数字主键默认排序方向：asc / desc；非数字主键不套用此方向。</summary>
    public string NumericPrimaryKeySort { get; set; } = "asc";

    /// <summary>追加列到堆叠排序的触发修饰键：alt / ctrl / shift。</summary>
    public string SortAppendModifier { get; set; } = "alt";

    /// <summary>单元格改动是否即时提交回库；关闭时改动先进待提交栏，由用户手动提交。</summary>
    public bool SubmitChangesImmediately { get; set; }

    /// <summary>为带有 JOIN 子句的查询启用编辑；关闭后含 JOIN 的结果保持只读，不进入就地改链路。</summary>
    public bool AllowEditJoinQueries { get; set; } = true;

    /// <summary>提交带有 JOIN 子句的查询更改之前显示 DML 预览；关闭后 JOIN 改动确认后直接走提交链路。</summary>
    public bool ShowDmlPreviewBeforeJoinCommit { get; set; } = true;

    // ---- URL 点击设置：四类链接默认全部不允许打开，逐项勾选后才放行对应协议。 ----

    /// <summary>URL 点击：允许打开安全链接（HTTPS）。</summary>
    public bool OpenSecureLinks { get; set; }

    /// <summary>URL 点击：允许打开标准链接（HTTP）。</summary>
    public bool OpenHttpLinks { get; set; }

    /// <summary>URL 点击：允许打开本地文件链接。</summary>
    public bool OpenLocalFileLinks { get; set; }

    /// <summary>URL 点击：未指定协议时假定 URL 使用 HTTP 协议后再判定。</summary>
    public bool AssumeHttpWhenProtocolMissing { get; set; }

    /// <summary>日期时间 / 时间戳显示格式（.NET 日期时间模式）。</summary>
    public string DateTimeFormat { get; set; } = "yyyy-MM-dd HH:mm:ss";

    /// <summary>带时区的日期时间 / 时间戳显示格式（DataGrip 口径 Z 输出无冒号偏移 +0800）。</summary>
    public string DateTimeWithZoneFormat { get; set; } = "yyyy-MM-dd HH:mm:ss Z";

    /// <summary>时间显示格式。</summary>
    public string TimeFormat { get; set; } = "HH:mm:ss";

    /// <summary>带时区的时间显示格式（DataGrip 口径 Z 输出无冒号偏移 +0800）。</summary>
    public string TimeWithZoneFormat { get; set; } = "HH:mm:ss Z";

    /// <summary>日期显示格式。</summary>
    public string DateFormat { get; set; } = "yyyy-MM-dd";

    /// <summary>时区偏移显示格式（DataGrip 口径 Z 输出无冒号偏移 +0800）。</summary>
    public string TimeZoneFormat { get; set; } = "Z";

    /// <summary>数据编辑器与查看器偏好回读；读不到的字段保留默认值。</summary>
    internal static void LoadDataEditorViews(JsonElement root, UiSettings settings)
    {
        if (root.TryGetProperty("sortViaOrderBy", out var sortByOrderBy))
        {
            settings.SortViaOrderBy = sortByOrderBy.GetBoolean();
        }

        if (root.TryGetProperty("numericPrimaryKeySort", out var primaryKeySort) && primaryKeySort.ValueKind == JsonValueKind.String)
        {
            settings.NumericPrimaryKeySort = primaryKeySort.GetString() == "desc" ? "desc" : "asc";
        }

        if (root.TryGetProperty("sortAppendModifier", out var appendModifier) && appendModifier.ValueKind == JsonValueKind.String)
        {
            settings.SortAppendModifier = appendModifier.GetString() switch
            {
                "ctrl" => "ctrl",
                "shift" => "shift",
                _ => "alt",
            };
        }

        if (root.TryGetProperty("submitChangesImmediately", out var immediate))
        {
            settings.SubmitChangesImmediately = immediate.GetBoolean();
        }

        if (root.TryGetProperty("allowEditJoinQueries", out var editJoin))
        {
            settings.AllowEditJoinQueries = editJoin.GetBoolean();
        }

        if (root.TryGetProperty("showDmlPreviewBeforeJoinCommit", out var previewJoin))
        {
            settings.ShowDmlPreviewBeforeJoinCommit = previewJoin.GetBoolean();
        }

        if (root.TryGetProperty("openSecureLinks", out var secureLinks))
        {
            settings.OpenSecureLinks = secureLinks.GetBoolean();
        }

        if (root.TryGetProperty("openHttpLinks", out var httpLinks))
        {
            settings.OpenHttpLinks = httpLinks.GetBoolean();
        }

        if (root.TryGetProperty("openLocalFileLinks", out var localLinks))
        {
            settings.OpenLocalFileLinks = localLinks.GetBoolean();
        }

        if (root.TryGetProperty("assumeHttpWhenProtocolMissing", out var assumeHttp))
        {
            settings.AssumeHttpWhenProtocolMissing = assumeHttp.GetBoolean();
        }

        if (root.TryGetProperty("dateTimeFormat", out var dateTime) && dateTime.ValueKind == JsonValueKind.String)
        {
            settings.DateTimeFormat = NormalizePattern(dateTime.GetString(), settings.DateTimeFormat);
        }

        if (root.TryGetProperty("dateTimeWithZoneFormat", out var dateTimeZone) && dateTimeZone.ValueKind == JsonValueKind.String)
        {
            settings.DateTimeWithZoneFormat = NormalizePattern(dateTimeZone.GetString(), settings.DateTimeWithZoneFormat);
        }

        if (root.TryGetProperty("timeFormat", out var time) && time.ValueKind == JsonValueKind.String)
        {
            settings.TimeFormat = NormalizePattern(time.GetString(), settings.TimeFormat);
        }

        if (root.TryGetProperty("timeWithZoneFormat", out var timeZone) && timeZone.ValueKind == JsonValueKind.String)
        {
            settings.TimeWithZoneFormat = NormalizePattern(timeZone.GetString(), settings.TimeWithZoneFormat);
        }

        if (root.TryGetProperty("dateFormat", out var date) && date.ValueKind == JsonValueKind.String)
        {
            settings.DateFormat = NormalizePattern(date.GetString(), settings.DateFormat);
        }

        if (root.TryGetProperty("timeZoneFormat", out var zone) && zone.ValueKind == JsonValueKind.String)
        {
            settings.TimeZoneFormat = NormalizePattern(zone.GetString(), settings.TimeZoneFormat);
        }
    }

    /// <summary>数据编辑器与查看器偏好落盘。</summary>
    internal void SaveDataEditorViews(Utf8JsonWriter writer)
    {
        writer.WriteBoolean("sortViaOrderBy", SortViaOrderBy);
        writer.WriteString("numericPrimaryKeySort", NumericPrimaryKeySort);
        writer.WriteString("sortAppendModifier", SortAppendModifier);
        writer.WriteBoolean("submitChangesImmediately", SubmitChangesImmediately);
        writer.WriteBoolean("allowEditJoinQueries", AllowEditJoinQueries);
        writer.WriteBoolean("showDmlPreviewBeforeJoinCommit", ShowDmlPreviewBeforeJoinCommit);
        writer.WriteBoolean("openSecureLinks", OpenSecureLinks);
        writer.WriteBoolean("openHttpLinks", OpenHttpLinks);
        writer.WriteBoolean("openLocalFileLinks", OpenLocalFileLinks);
        writer.WriteBoolean("assumeHttpWhenProtocolMissing", AssumeHttpWhenProtocolMissing);
        writer.WriteString("dateTimeFormat", DateTimeFormat);
        writer.WriteString("dateTimeWithZoneFormat", DateTimeWithZoneFormat);
        writer.WriteString("timeFormat", TimeFormat);
        writer.WriteString("timeWithZoneFormat", TimeWithZoneFormat);
        writer.WriteString("dateFormat", DateFormat);
        writer.WriteString("timeZoneFormat", TimeZoneFormat);
    }

    /// <summary>格式串读不到或被清空时回退默认模式；空串留给格式化出口显式兜底，不落空字符串。</summary>
    private static string NormalizePattern(string? pattern, string fallback) =>
        string.IsNullOrWhiteSpace(pattern) ? fallback : pattern!;
}
