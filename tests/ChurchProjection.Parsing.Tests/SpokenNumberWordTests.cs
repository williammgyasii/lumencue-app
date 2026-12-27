using ChurchProjection.Core.Parsing;
using Xunit;

namespace ChurchProjection.Parsing.Tests;

public class SpokenNumberWordTests
{
    private static List<string> Spoken(string heard)
        => ScriptureReferenceParser.ExtractFromSpoken(heard).Select(r => $"{r.Book} {r.Chapter}:{r.VerseStart}").ToList();

    [Theory]
    [InlineData("Number one, if it is recurring, you're dealing with the devil.")]
    [InlineData("point number 4")]
    [InlineData("number 4")]
    public void When_the_pastor_counts_his_points_then_no_reference_is_suggested(string heard)
    {
        Assert.Empty(Spoken(heard));
    }

    [Fact]
    public void When_the_pastor_says_verse_number_then_only_the_verse_he_named_is_suggested()
    {
        Assert.Equal(["Hebrews 4:12"], Spoken("Yeah. Hebrews 4, verse number 12."));
    }

    [Fact]
    public void When_the_pastor_names_the_book_of_numbers_then_it_is_still_suggested()
    {
        Assert.Equal(["Numbers 4:1"], Spoken("turn to Numbers 4"));
    }
}
