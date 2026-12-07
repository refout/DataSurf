using DataSurf.Core.Values;
using DataSurf.Desktop.Grid.View;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// 网格单元格日期时间格式化出口回归：自定义模式生效，非法 / 空模式回退默认，
/// 非时间值保持原渲染。出口在 <see cref="ResultGridView"/> 静态格式化开关上，
/// 走共享 headless 调度线程，避免在 xUnit 池线程上裸建控件触发跨线程校验。
/// </summary>
public sealed class GridTemporalFormatHeadlessTests
{
    [Fact]
    public async Task OutletAppliesCustomTemporalPatterns()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var restoreFormats = ResultGridView.TemporalFormats;
                var restoreZone = ResultGridView.DisplayTimeZone;
                try
                {
                    ResultGridView.DisplayTimeZone = null;
                    ResultGridView.TemporalFormats = new TemporalFormats(
                        "yyyy/MM/dd HH:mm",
                        "HH:mm:ss zzz",
                        "HH:mm",
                        "HH:mm zzz",
                        "dd-MM-yyyy",
                        "zzz");

                    return new
                    {
                        dateTime = ResultGridView.DebugFormatValue(new DateTime(2026, 1, 31, 9, 30, 0)),
                        withZone = ResultGridView.DebugFormatValue(
                            new DateTimeOffset(2026, 1, 31, 9, 30, 0, TimeSpan.FromHours(8))),
                        date = ResultGridView.DebugFormatValue(new DateOnly(2026, 1, 31)),
                        time = ResultGridView.DebugFormatValue(new TimeOnly(9, 30)),
                    };
                }
                finally
                {
                    ResultGridView.TemporalFormats = restoreFormats;
                    ResultGridView.DisplayTimeZone = restoreZone;
                }
            },
            CancellationToken.None);

        Assert.Equal("2026/01/31 09:30", report.dateTime);
        Assert.Equal("09:30:00 +08:00", report.withZone);
        Assert.Equal("31-01-2026", report.date);
        Assert.Equal("09:30", report.time);
    }

    [Fact]
    public async Task OutletFallsBackWhenPatternInvalidOrEmpty()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var restoreFormats = ResultGridView.TemporalFormats;
                try
                {
                    ResultGridView.TemporalFormats = TemporalFormats.Default with { DateTime = "%" };
                    var expected = ResultGridView.DebugFormatValue(new DateTime(2026, 1, 31, 9, 30, 0));

                    ResultGridView.TemporalFormats = TemporalFormats.Default with { DateTime = string.Empty };
                    var empty = ResultGridView.DebugFormatValue(new DateTime(2026, 1, 31, 9, 30, 0));

                    return new { expected, empty };
                }
                finally
                {
                    ResultGridView.TemporalFormats = restoreFormats;
                }
            },
            CancellationToken.None);

        Assert.Equal(report.expected, report.empty);
        Assert.Equal("2026-01-31 09:30:00", report.expected);
    }

    [Fact]
    public async Task OutletKeepsNullAndNonTemporalRendering()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var restoreFormats = ResultGridView.TemporalFormats;
                try
                {
                    return new
                    {
                        nullText = ResultGridView.DebugFormatValue(null),
                        number = ResultGridView.DebugFormatValue(42),
                        text = ResultGridView.DebugFormatValue("2026-01-31 09:30:00"),
                    };
                }
                finally
                {
                    ResultGridView.TemporalFormats = restoreFormats;
                }
            },
            CancellationToken.None);

        Assert.Equal("NULL", report.nullText);
        Assert.Equal("42", report.number);
        Assert.Equal("2026-01-31 09:30:00", report.text);
    }
}
