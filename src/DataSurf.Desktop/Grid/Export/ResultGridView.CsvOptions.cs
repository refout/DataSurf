using DataSurf.Core.Settings;

namespace DataSurf.Desktop.Grid.View;

internal sealed partial class ResultGridView
{
    private static CsvExportOptions? _csvOptions;

    /// <summary>当前生效的 CSV 选项；首次取用从既有 <see cref="UiSettings"/> 读出，不落新存储。</summary>
    internal static CsvExportOptions CsvOptions => _csvOptions ??= LoadCsvOptions();

    private static CsvExportOptions LoadCsvOptions()
    {
        try
        {
            return CsvExportOptions.FromSettings(UiSettings.CreateDefault());
        }
        catch (IOException)
        {
            return CsvExportOptions.Default;
        }
    }

    /// <summary>把面板确认后的选项写回既有 <see cref="UiSettings"/>，并刷新静态缓存。</summary>
    internal static void SaveCsvOptions(CsvExportOptions options)
    {
        try
        {
            var settings = UiSettings.CreateDefault();
            options.ApplyTo(settings);
            settings.Save();
        }
        catch (IOException)
        {
            // 写配置失败不打断导出，内存里的选项仍然生效。
        }

        _csvOptions = options;
    }

    /// <summary>自检：按给定选项拼当前可见行的 CSV，便于回读分隔符、表头与 NULL 占位。</summary>
    internal string DebugCsvWithOptions(CsvExportOptions options)
    {
        if (_result is null)
        {
            return string.Empty;
        }

        var headers = ColumnNames.ToArray();
        var rows = _rows.Select(row => Enumerable.Range(0, _result.Columns.Count)
            .Select(column => row.Current(column) is null or DBNull
                ? options.NullText
                : Format(row.Current(column)))
            .ToArray());
        return CsvExportOptions.Build(headers, rows, options);
    }

    /// <summary>自检：回读当前 CSV 选项。</summary>
    internal static CsvExportOptions DebugCurrentCsvOptions() => CsvOptions;

    /// <summary>自检：绕过面板直接落选项，等价于面板点确定。</summary>
    internal static void DebugSaveCsvOptions(CsvExportOptions options) => SaveCsvOptions(options);
}
