using ChurchProjection.Core.Models.Theme;
using ChurchProjection.Core.Services;
using ChurchProjection.Infrastructure.Services;
using Xunit;

namespace ChurchProjection.Parsing.Tests;

public class ThemeTimerTests
{
    [Theory]
    [InlineData(299, "4:59")]
    [InlineData(30, "0:30")]
    [InlineData(1, "0:01")]
    [InlineData(3600, "1:00:00")]
    [InlineData(3725, "1:02:05")]
    public void When_time_is_left_then_it_shows_minutes_and_seconds(int seconds, string expected)
    {
        Assert.Equal(expected, TimerDisplay.Format(TimeSpan.FromSeconds(seconds)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void When_the_timer_reaches_zero_then_nothing_shows(int seconds)
    {
        Assert.Null(TimerDisplay.Format(TimeSpan.FromSeconds(seconds)));
    }

    [Fact]
    public void When_part_of_a_second_is_left_then_it_rounds_up_so_zero_is_never_shown()
    {
        Assert.Equal("0:01", TimerDisplay.Format(TimeSpan.FromMilliseconds(400)));
    }

    [Fact]
    public void When_a_timer_starts_then_every_screen_sees_when_it_ends()
    {
        var projection = new ProjectionService();
        DateTime? endsUtc = null;
        using var sub = projection.TimerEndsUtc.Subscribe(t => endsUtc = t);

        projection.StartTimer(TimeSpan.FromMinutes(3));

        Assert.NotNull(endsUtc);
        Assert.InRange((endsUtc!.Value - DateTime.UtcNow).TotalSeconds, 170, 180);
    }

    [Fact]
    public void When_the_timer_is_stopped_then_it_ends_for_every_screen()
    {
        var projection = new ProjectionService();
        DateTime? endsUtc = DateTime.UtcNow;
        using var sub = projection.TimerEndsUtc.Subscribe(t => endsUtc = t);

        projection.StartTimer(TimeSpan.FromMinutes(3));
        projection.StopTimer();

        Assert.Null(endsUtc);
    }

    [Fact]
    public async Task When_the_timer_runs_out_then_it_ends_by_itself()
    {
        var projection = new ProjectionService();
        DateTime? endsUtc = DateTime.UtcNow;
        using var sub = projection.TimerEndsUtc.Subscribe(t => endsUtc = t);

        projection.StartTimer(TimeSpan.FromMilliseconds(50));
        await Task.Delay(500);

        Assert.Null(endsUtc);
    }

    [Fact]
    public void When_a_slide_changes_then_the_timer_keeps_running()
    {
        var projection = new ProjectionService();
        DateTime? endsUtc = null;
        using var sub = projection.TimerEndsUtc.Subscribe(t => endsUtc = t);

        projection.StartTimer(TimeSpan.FromMinutes(3));
        projection.ProjectSlide(ChurchProjection.Core.Models.Slides.Slide.Blank());
        projection.ClearText();

        Assert.NotNull(endsUtc);
    }

    [Fact]
    public void When_a_theme_with_a_timer_box_is_copied_then_the_copy_has_its_own_box()
    {
        var theme = new Theme { TimerRegion = new ThemeRegion { X = 1500, Y = 40, Width = 360, Height = 140 } };

        var copy = theme.Clone();
        copy.TimerRegion!.X = 10;

        Assert.Equal(1500, theme.TimerRegion.X);
    }
}
