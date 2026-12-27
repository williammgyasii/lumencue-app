using System;
using System.Text.Json;
using ChurchProjection.Core.Models.Slides;
using ChurchProjection.Core.Services;
using Xunit;

namespace ChurchProjection.Parsing.Tests;

public class SermonLogTests
{
    private static readonly DateTimeOffset At = new(2026, 12, 20, 10, 42, 15, TimeSpan.FromHours(-5));

    private static JsonElement Parse(string? line)
    {
        Assert.NotNull(line);
        return JsonDocument.Parse(line!).RootElement;
    }

    [Fact]
    public void WHEN_the_pastor_finishes_a_sentence_THEN_it_is_logged_as_heard_with_the_time()
    {
        var line = Parse(new SermonLog().Heard(At, "turn with me to Romans eight verse twenty eight"));

        Assert.Equal("heard", line.GetProperty("kind").GetString());
        Assert.Equal("turn with me to Romans eight verse twenty eight", line.GetProperty("text").GetString());
        Assert.Equal(At, line.GetProperty("t").GetDateTimeOffset());
    }

    [Fact]
    public void WHEN_a_sentence_is_empty_THEN_nothing_is_logged()
    {
        Assert.Null(new SermonLog().Heard(At, "  "));
    }

    [Fact]
    public void WHEN_the_app_suggests_a_verse_THEN_it_is_logged_once_not_on_every_refresh()
    {
        var log = new SermonLog();
        var romans = new AiSuggestion("rom-8-28", "Romans 8:28", "And we know…", "KJV", 0.91, "reference");

        var first = Parse(log.Detected(At, romans));
        Assert.Equal("detected", first.GetProperty("kind").GetString());
        Assert.Equal("Romans 8:28", first.GetProperty("title").GetString());
        Assert.Equal("reference", first.GetProperty("match").GetString());
        Assert.Equal(0.91, first.GetProperty("score").GetDouble());

        Assert.Null(log.Detected(At.AddSeconds(30), romans));
        Assert.NotNull(log.Detected(At.AddMinutes(6), romans));
    }

    [Fact]
    public void WHEN_a_verse_goes_live_THEN_its_type_title_and_translation_are_logged()
    {
        var slide = new Slide { Type = SlideType.Scripture, Title = "Romans 8:28", Body = "And we know…", Footer = "KJV" };

        var line = Parse(new SermonLog().Live(At, slide));

        Assert.Equal("live", line.GetProperty("kind").GetString());
        Assert.Equal("Scripture", line.GetProperty("type").GetString());
        Assert.Equal("Romans 8:28", line.GetProperty("title").GetString());
        Assert.Equal("KJV", line.GetProperty("footer").GetString());
    }

    [Fact]
    public void WHEN_the_screen_blanks_clears_text_or_repeats_the_same_slide_THEN_nothing_is_logged()
    {
        var log = new SermonLog();
        var slide = new Slide { Type = SlideType.Scripture, Title = "John 3:16", Body = "For God so loved" };

        Assert.Null(log.Live(At, Slide.Blank()));
        Assert.Null(log.Live(At, Slide.TextCleared(slide)));
        Assert.NotNull(log.Live(At, slide));
        Assert.Null(log.Live(At.AddSeconds(1), slide));
    }

    [Fact]
    public void Lines_stay_readable_with_quotes_and_curly_apostrophes()
    {
        var line = new SermonLog().Heard(At, "God’s \"love\"");

        Assert.Contains("God’s", line);
    }
}
