using ChurchProjection.Core.Services;
using Xunit;

namespace ChurchProjection.Parsing.Tests;

public class NdiHealthStatsTests
{
    [Fact]
    public void Window_reports_paints_skips_and_timings_then_resets()
    {
        var stats = new NdiHealthStats();
        stats.RecordPaint(4);
        stats.RecordPaint(10);
        stats.RecordSkip();
        stats.RecordTickGap(66);
        stats.RecordTickGap(140);

        var window = stats.TakeWindow();

        Assert.Equal(2, window.Painted);
        Assert.Equal(1, window.Skipped);
        Assert.Equal(7, window.AveragePaintMs);
        Assert.Equal(10, window.MaxPaintMs);
        Assert.Equal(140, window.LongestTickGapMs);

        var next = stats.TakeWindow();
        Assert.Equal(0, next.Painted);
        Assert.Equal(0, next.Skipped);
        Assert.Equal(0, next.AveragePaintMs);
        Assert.Equal(0, next.LongestTickGapMs);
    }

    [Fact]
    public void Paint_longer_than_one_frame_counts_as_slow()
    {
        var stats = new NdiHealthStats();
        stats.RecordPaint(NdiHealthStats.FrameBudgetMs - 1);
        stats.RecordPaint(NdiHealthStats.FrameBudgetMs + 1);

        Assert.Equal(1, stats.TakeWindow().SlowPaints);
    }

    [Theory]
    [InlineData(66, false)]
    [InlineData(NdiHealthStats.StallMs, true)]
    [InlineData(2000, true)]
    public void A_long_gap_between_ticks_is_a_stall(double gapMs, bool stall)
    {
        Assert.Equal(stall, NdiHealthStats.IsStall(gapMs));
    }
}
