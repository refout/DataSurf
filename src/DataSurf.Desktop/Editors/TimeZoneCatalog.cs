namespace DataSurf.Desktop.Editors;
/// <summary>设置页与连接表单共用同一份时区清单，避免两处可选值不一致。</summary>
internal static class TimeZoneCatalog
{
    public static readonly string[] Names =
    {
        "跟随系统", "UTC", "Asia/Shanghai", "Asia/Tokyo", "Europe/London", "America/New_York",
    };

    public static readonly string[] Values =
    {
        string.Empty, "UTC", "Asia/Shanghai", "Asia/Tokyo", "Europe/London", "America/New_York",
    };

    public static int Index(string? timeZone)
    {
        var index = Array.FindIndex(Values, value => value.Equals(timeZone, StringComparison.OrdinalIgnoreCase));
        return index < 0 ? 0 : index;
    }

    public static string Value(int index) =>
        index >= 0 && index < Values.Length ? Values[index] : string.Empty;

    public static TimeZoneInfo? Resolve(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return null;
        }

        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(id);
        }
        catch (TimeZoneNotFoundException)
        {
            return null;
        }
        catch (InvalidTimeZoneException)
        {
            return null;
        }
    }
}
