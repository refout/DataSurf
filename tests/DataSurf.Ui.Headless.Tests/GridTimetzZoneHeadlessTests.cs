using DataSurf.Core.Values;
using DataSurf.Desktop.Grid.View;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// 网格出口对 PG timetz 的类型名投影，以及显示时区设置对带偏移值的边界回归。
/// 走共享 headless 调度线程，避免在 xUnit 池线程上裸建控件触发跨线程校验。
/// 本类改写 ResultGridView 进程级静态格式 / 时区口径，挂进不并行的静态口径集合
/// （见 <see cref="ShellWindowStaticStateCollection"/>）。
/// </summary>
[Collection(ShellWindowStaticStateCollection.Name)]
public sealed class GridTimetzZoneHeadlessTests
{
    [Fact]
    public async Task OutletProjectsTimetzByTypeName()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var restoreFormats = ResultGridView.TemporalFormats;
                try
                {
                    ResultGridView.TemporalFormats = TemporalFormats.Default with
                    {
                        TimeWithZone = "HH:mm:ss zzz",
                    };
                    // Npgsql 对 timetz 返回日期为 0001-01-01 的 DateTimeOffset。
                    var dto = new DateTimeOffset(1, 1, 1, 9, 30, 0, TimeSpan.FromHours(8));

                    return new
                    {
                        projected = ResultGridView.DebugFormatValue(dto, "timetz"),
                        plain = ResultGridView.DebugFormatValue(dto, null),
                    };
                }
                finally
                {
                    ResultGridView.TemporalFormats = restoreFormats;
                }
            },
            CancellationToken.None);

        Assert.Equal("09:30:00 +08:00", report.projected);
        Assert.DoesNotContain("0001", report.projected);
        Assert.Contains("0001", report.plain);
    }

    [Fact]
    public async Task DisplayTimeZoneDoesNotRetouchOffsetValues()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var restoreZone = ResultGridView.DisplayTimeZone;
                try
                {
                    var dto = new DateTimeOffset(2026, 1, 31, 9, 30, 0, TimeSpan.FromHours(8));
                    var carrier = new TimeWithOffset(new TimeOnly(9, 30, 0), TimeSpan.FromHours(8));

                    ResultGridView.DisplayTimeZone = null;
                    var dtoWithoutZone = ResultGridView.DebugFormatValue(dto);
                    var carrierWithoutZone = ResultGridView.DebugFormatValue(carrier);

                    var farZone = TimeZoneInfo.CreateCustomTimeZone(
                        "ds-far-zone", TimeSpan.FromHours(-5), "DS Far Zone", "DS Far Zone");
                    ResultGridView.DisplayTimeZone = farZone;
                    var dtoWithZone = ResultGridView.DebugFormatValue(dto);
                    var carrierWithZone = ResultGridView.DebugFormatValue(carrier);

                    return new
                    {
                        dtoWithoutZone,
                        dtoWithZone,
                        carrierWithoutZone,
                        carrierWithZone,
                        dtoUtc = dto.UtcDateTime,
                        dtoOffset = dto.Offset,
                    };
                }
                finally
                {
                    ResultGridView.DisplayTimeZone = restoreZone;
                }
            },
            CancellationToken.None);

        // 带偏移的值切换显示时区后展示文本不变，原始 UtcDateTime 与 Offset 不被改写。
        Assert.Equal(report.dtoWithoutZone, report.dtoWithZone);
        Assert.Equal(report.carrierWithoutZone, report.carrierWithZone);
        Assert.Equal(TimeSpan.FromHours(8), report.dtoOffset);
        Assert.Equal(
            new DateTimeOffset(2026, 1, 31, 9, 30, 0, TimeSpan.FromHours(8)).UtcDateTime,
            report.dtoUtc);
    }
}
