using ChurchProjection.Core.WordStudy;
using Xunit;

namespace ChurchProjection.Parsing.Tests;

public class VerseHighlightTests
{
    private const string Isaiah62v6 =
        "I have set watchmen upon thy walls, O Jerusalem, which shall never hold their peace day nor night: ye that make mention of the LORD, keep not silence,";

    [Fact]
    public void When_mazkirim_is_on_the_strip_then_ye_that_make_mention_is_found_in_the_verse()
    {
        Assert.Equal((Isaiah62v6.IndexOf("ye that", StringComparison.Ordinal), 20), VerseHighlight.Find(Isaiah62v6, "ye that make mention"));
    }

    [Fact]
    public void When_the_phrase_differs_in_capitals_then_it_is_still_found()
    {
        Assert.Equal((0, 8), VerseHighlight.Find("The LORD is my shepherd", "the Lord"));
    }

    [Fact]
    public void When_the_phrase_sits_inside_a_longer_word_then_only_the_whole_word_is_taken()
    {
        Assert.Equal((9, 2), VerseHighlight.Find("God also so loved", "so"));
    }

    [Theory]
    [InlineData("watchmen of Zion")]
    [InlineData(null)]
    [InlineData("")]
    public void When_the_verse_has_no_such_wording_then_nothing_is_highlighted(string? phrase)
    {
        Assert.Null(VerseHighlight.Find(Isaiah62v6, phrase));
    }
}
