using System;
using System.Linq;
using ChurchProjection.Core.Models.Slides;
using ChurchProjection.Core.Services;
using ChurchProjection.Infrastructure.Services;
using Xunit;

namespace ChurchProjection.Parsing.Tests;

public class ClearTextTests
{
    [Fact]
    public void Clearing_a_lyric_keeps_its_type_so_the_theme_and_background_stay()
    {
        var lyric = new Slide { Type = SlideType.Lyric, Title = "Way Maker", Body = "You are here", Footer = "CCLI" };

        var cleared = Slide.TextCleared(lyric);

        Assert.Equal(SlideType.Lyric, cleared.Type);
        Assert.Equal(string.Empty, cleared.Title);
        Assert.Equal(string.Empty, cleared.Body);
        Assert.Equal(string.Empty, cleared.Footer);
    }

    [Fact]
    public void Clearing_while_blank_stays_blank()
    {
        Assert.Equal(SlideType.Blank, Slide.TextCleared(Slide.Blank()).Type);
    }

    [Fact]
    public void Clearing_a_clock_stops_the_clock_but_keeps_its_theme()
    {
        var cleared = Slide.TextCleared(Slide.Clock("Service starts"));

        Assert.Equal(SlideType.Clock, cleared.Type);
        Assert.False(cleared.HasLiveClock);
    }

    [Fact]
    public void Clocks_and_countdowns_tick()
    {
        Assert.True(Slide.Clock("Now").HasLiveClock);
        Assert.True(Slide.Countdown(DateTime.UtcNow.AddMinutes(5), "Starting in", "Welcome").HasLiveClock);
        Assert.False(new Slide { Type = SlideType.Scripture, Body = "John 3:16" }.HasLiveClock);
    }

    [Fact]
    public void ClearText_shows_an_empty_slide_and_the_arrow_does_not_bring_text_back()
    {
        var projection = new ProjectionService();
        projection.ProjectDeck(new SlideDeck(Enumerable.Range(1, 3)
            .Select(v => new Slide { Type = SlideType.Scripture, Body = $"verse {v}" }).ToList()));

        projection.ClearText();

        Assert.Equal(SlideType.Scripture, projection.Current.Type);
        Assert.Equal(string.Empty, projection.Current.Body);
        Assert.False(projection.MoveNext());
    }

    [Fact]
    public void F2_clears_text_and_Esc_still_blanks()
    {
        Assert.Equal(OperatorShortcutAction.ClearText, OperatorShortcuts.Resolve("F2"));
        Assert.Equal(OperatorShortcutAction.Blank, OperatorShortcuts.Resolve("Escape"));
        Assert.Equal(OperatorShortcutAction.None, OperatorShortcuts.Resolve("F2", isTextInput: true));
    }

    [Fact]
    public void Cheatsheet_lists_F2_clear_text()
    {
        Assert.Contains(OperatorShortcutChrome.Rows, r => r.KeyLabel == "F2" && r.ActionLabel == "Clear text");
    }
}
