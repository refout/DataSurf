using System.Text.Json;

namespace DataSurf.Core.Settings;

/// <summary>表数据页列布局的偏好文件段落；实现见 ColumnLayoutCodec。</summary>
public sealed partial class UiSettings
{
    /// <summary>表数据页列布局：键 连接名|schema.table，值 <see cref="Results.GridParity.ColumnLayoutCodec"/> 编码串。</summary>
    public Dictionary<string, string> TableColumnLayouts { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>从 ui.json 根节点读 tableColumnLayouts；值不是字符串的行跳过。</summary>
    private void ApplyTableColumnLayouts(JsonElement root)
    {
        if (!root.TryGetProperty("tableColumnLayouts", out var layouts) || layouts.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        foreach (var entry in layouts.EnumerateObject())
        {
            if (entry.Value.ValueKind == JsonValueKind.String)
            {
                TableColumnLayouts[entry.Name] = entry.Value.GetString() ?? string.Empty;
            }
        }
    }

    /// <summary>写 tableColumnLayouts 对象；空表也写，保持文件结构稳定。</summary>
    private void WriteTableColumnLayouts(Utf8JsonWriter writer)
    {
        writer.WriteStartObject("tableColumnLayouts");
        foreach (var (table, encoded) in TableColumnLayouts)
        {
            writer.WriteString(table, encoded);
        }

        writer.WriteEndObject();
    }
}
