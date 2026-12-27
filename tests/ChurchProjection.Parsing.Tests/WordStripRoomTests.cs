using ChurchProjection.Core.WordStudy;
using Xunit;

namespace ChurchProjection.Parsing.Tests;

public class WordStripRoomTests
{
    [Fact]
    public void When_the_verse_box_reaches_under_the_strip_then_it_ends_where_the_strip_starts()
    {
        Assert.Equal((109.0, WordStripRoom.StripTop - 109), WordStripRoom.Fit(109, 957));
    }

    [Fact]
    public void When_a_box_ends_above_the_strip_then_it_is_left_alone()
    {
        Assert.Equal((27.7, 62.2), WordStripRoom.Fit(27.7, 62.2));
    }

    [Fact]
    public void When_a_box_sits_under_the_strip_then_it_moves_up_to_just_above_it()
    {
        Assert.Equal((WordStripRoom.StripTop - 41.2, 41.2), WordStripRoom.Fit(998.8, 41.2));
    }
}
