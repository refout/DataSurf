using DataSurf.Core.Values;

namespace DataSurf.Core.Tests;

/// <summary>自定义日期 / 时间格式模式到展示文本的回归；非法模式退回默认口径。</summary>
public sealed class TemporalDisplayTests
{
    [Fact]
    public void DateTimeAppliesCustomPattern()
    {
        var formats = TemporalFormats.Default with { DateTime = "yyyy/MM/dd" };

        var text = TemporalDisplay.Format(new DateTime(2026, 1, 31, 9, 30, 0), formats);

        Assert.Equal("2026/01/31", text);
    }

    [Fact]
    public void DateTimeOffsetAppliesWithZonePattern()
    {
        var formats = TemporalFormats.Default with { DateTimeWithZone = "HH:mm:ss zzz" };
        var value = new DateTimeOffset(2026, 1, 31, 9, 30, 0, TimeSpan.FromHours(8));

        var text = TemporalDisplay.Format(value, formats);

        Assert.Equal("09:30:00 +08:00", text);
    }

    [Fact]
    public void DateOnlyAndTimeOnlyUseTheirPatterns()
    {
        var formats = TemporalFormats.Default with { Date = "dd-MM-yyyy", Time = "HH:mm" };

        Assert.Equal("31-01-2026", TemporalDisplay.Format(new DateOnly(2026, 1, 31), formats));
        Assert.Equal("09:30", TemporalDisplay.Format(new TimeOnly(9, 30), formats));
    }

    [Fact]
    public void InvalidPatternFallsBackToDefault()
    {
        var formats = TemporalFormats.Default with { DateTime = "%" };

        var text = TemporalDisplay.Format(new DateTime(2026, 1, 31, 9, 30, 0), formats);

        Assert.Equal(TemporalDisplay.Format(new DateTime(2026, 1, 31, 9, 30, 0), TemporalFormats.Default), text);
    }

    [Fact]
    public void NonTemporalValueConvertsAsPlainText()
    {
        Assert.Equal("42", TemporalDisplay.Format(42, TemporalFormats.Default));
        Assert.Equal(string.Empty, TemporalDisplay.Format(null, TemporalFormats.Default));
    }

    [Fact]
    public void CrossProviderTemporalTypesFollowTheirClrBranch()
    {
        var formats = TemporalFormats.Default with
        {
            DateTime = "yyyy/MM/dd HH:mm",
            DateTimeWithZone = "HH:mm:ss zzz",
        };

        // MySQL datetime 落到 DateTime 分支。
        Assert.Equal("2026/01/31 09:30",
            TemporalDisplay.Format(new DateTime(2026, 1, 31, 9, 30, 0), formats));
        // PG timestamptz 与 SQL Server datetimeoffset 落到 DateTimeOffset 分支。
        var offset = new DateTimeOffset(2026, 1, 31, 9, 30, 0, TimeSpan.FromHours(8));
        Assert.Equal("09:30:00 +08:00", TemporalDisplay.Format(offset, formats));
        // SQLite 文本原样走非时间分支，不套日期模式。
        Assert.Equal("2026-01-31 09:30:00",
            TemporalDisplay.Format("2026-01-31 09:30:00", formats));
    }

    [Fact]
    public void EmptyPatternFallsBackToDefault()
    {
        var formats = TemporalFormats.Default with { DateTime = "   " };

        var text = TemporalDisplay.Format(new DateTime(2026, 1, 31, 9, 30, 0), formats);

        Assert.Equal(
            TemporalDisplay.Format(new DateTime(2026, 1, 31, 9, 30, 0), TemporalFormats.Default),
            text);
    }
}
