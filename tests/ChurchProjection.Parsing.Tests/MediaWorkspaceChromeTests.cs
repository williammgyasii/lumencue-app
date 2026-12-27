using ChurchProjection.Core.Services;
using Xunit;

namespace ChurchProjection.Parsing.Tests;

public class MediaWorkspaceChromeTests
{
    [Fact]
    public void Collapses_utility_bars_in_media_mode()
    {
        Assert.False(MediaWorkspaceChrome.UtilityBarsExpanded(isMediaMode: true));
    }

    [Fact]
    public void Expands_utility_bars_in_bible_or_songs()
    {
        Assert.True(MediaWorkspaceChrome.UtilityBarsExpanded(isMediaMode: false));
    }

    [Fact]
    public void When_the_app_opens_then_backgrounds_start_collapsed()
    {
        Assert.False(MediaWorkspaceChrome.BackgroundsExpandedAtStart);
    }

    [Fact]
    public void When_switching_to_bible_or_songs_then_collapsed_backgrounds_stay_collapsed()
    {
        Assert.False(MediaWorkspaceChrome.BackgroundsExpanded(isMediaMode: false, current: false));
    }

    [Fact]
    public void When_the_operator_opened_backgrounds_then_switching_to_bible_or_songs_keeps_them_open()
    {
        Assert.True(MediaWorkspaceChrome.BackgroundsExpanded(isMediaMode: false, current: true));
    }

    [Fact]
    public void When_switching_to_media_then_backgrounds_collapse()
    {
        Assert.False(MediaWorkspaceChrome.BackgroundsExpanded(isMediaMode: true, current: true));
    }
}
