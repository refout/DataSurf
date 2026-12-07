using System.Globalization;
using System.Text;
using DataSurf.Sql.Structure;

namespace DataSurf.Core.Actions;

/// <summary>参数对话框里的一行：占位符名、风格、原区间与编辑后的原始值。</summary>
public sealed record ParameterEntry(string Name, SqlParameterStyle Style, int Start, int Length, string RawValue);

/// <summary>
/// 带参数 SQL 的参数编辑模型：扫描 $1 / ? / @p0 三类占位符，保存每行录入的原始值；
/// 出界定时既给绑定用的参数数组，也给回填/预览用的字面量展开 SQL。
/// 值不拼进原语句做语法改写，绑定层仍按占位符风格传参。
/// </summary>
public sealed class ParameterEditModel
{
    private readonly string _sql;
    private readonly Dictionary<string, string> _values = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>扫描 SQL 里的占位符并初始化参数行。</summary>
    /// <param name="sql">带占位符的原始 SQL。</param>
    public ParameterEditModel(string sql)
    {
        _sql = sql ?? string.Empty;
        var scanned = SqlParameters.Scan(_sql);
        var entries = new List<ParameterEntry>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var parameter in scanned)
        {
            if (!seen.Add(parameter.Name))
            {
                continue;
            }

            entries.Add(new ParameterEntry(parameter.Name, parameter.Style, parameter.Start, parameter.Length, string.Empty));
            _values[parameter.Name] = string.Empty;
        }

        Entries = entries;
    }

    /// <summary>扫描到的参数行；位置型按出现顺序，具名按名字去重。</summary>
    public IReadOnlyList<ParameterEntry> Entries { get; }

    /// <summary>录入某个参数的原始值；空串表示未提供。</summary>
    public void SetValue(string name, string? raw) => _values[name] = raw ?? string.Empty;

    /// <summary>按行序号录入参数值；位置型占位符按出现顺序定位。</summary>
    public void SetValue(int index, string? raw)
    {
        if (index >= 0 && index < Entries.Count)
        {
            SetValue(Entries[index].Name, raw);
        }
    }

    /// <summary>取某个参数的原始值。</summary>
    public string GetValue(string name) => _values.TryGetValue(name, out var value) ? value : string.Empty;

    /// <summary>绑定参数数组：数字/布尔按原值，其余按字符串；空值给 null。</summary>
    public IReadOnlyList<object?> Parameters() =>
        Entries.Select(entry => Coerce(GetValue(entry.Name))).ToArray();

    /// <summary>字面量展开 SQL：用预览字面量替换占位符，仅用于阅读理解与回查。</summary>
    public string BoundSql()
    {
        var replacements = Entries
            .Select(entry => (entry.Start, entry.Length, Literal(GetValue(entry.Name))))
            .OrderByDescending(item => item.Start)
            .ToArray();
        var builder = new StringBuilder(_sql);
        foreach (var (start, length, replacement) in replacements)
        {
            builder.Remove(start, length).Insert(start, replacement);
        }

        return builder.ToString();
    }

    private static object? Coerce(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        var text = raw.Trim();
        if (text.Equals("true", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (text.Equals("false", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var integer))
        {
            return integer;
        }

        if (decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var number))
        {
            return number;
        }

        return text.Trim('\'');
    }

    private static string Literal(string raw)
    {
        var value = Coerce(raw);
        return value switch
        {
            null => "NULL",
            bool flag => flag ? "true" : "false",
            long or int or decimal or double or float => Convert.ToString(value, CultureInfo.InvariantCulture) ?? "NULL",
            string text => "'" + text.Replace("'", "''", StringComparison.Ordinal) + "'",
            _ => "NULL",
        };
    }
}
