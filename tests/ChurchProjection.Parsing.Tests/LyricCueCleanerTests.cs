using ChurchProjection.Infrastructure.Parsing;
using Xunit;

namespace ChurchProjection.Parsing.Tests;

public class LyricCueCleanerTests
{
    [Theory]
    [InlineData("Me (X1)")]
    [InlineData("Choir (x2)")]
    [InlineData("Choir (X2)")]
    [InlineData("Me only")]
    [InlineData("All:")]
    [InlineData("Leader x3")]
    [InlineData("(x2)")]
    [InlineData("x4")]
    [InlineData("Repeat")]
    public void When_a_line_is_only_a_singer_or_repeat_cue_then_it_is_removed(string cue)
    {
        Assert.Equal("Your word is truth", LyricCueCleaner.Clean($"{cue}\nYour word is truth"));
    }

    [Fact]
    public void When_a_lyric_ends_with_a_repeat_mark_then_the_mark_is_removed()
    {
        Assert.Equal("Your word is truth", LyricCueCleaner.Clean("Your word is truth (x2)"));
    }

    [Fact]
    public void When_a_section_word_carries_directions_then_only_the_section_word_is_kept()
    {
        Assert.Equal("Bridge\nMagnify", LyricCueCleaner.Clean("Bridge as many times as called\nMagnify"));
    }

    [Theory]
    [InlineData("Me and my house will serve the Lord")]
    [InlineData("All of my days")]
    [InlineData("(In the heaven and the earth)")]
    public void When_a_line_is_a_real_lyric_then_it_is_kept(string lyric)
    {
        Assert.Equal(lyric, LyricCueCleaner.Clean(lyric));
    }

    [Fact]
    public void When_a_call_and_response_sheet_is_parsed_then_no_cue_reaches_a_section()
    {
        const string raw = """
            Me (X1)
            Your words is truth 

            Choir (X1)
            Your word is truth

            Choir (x2)
            The world is in your hands

            Bridge as many times as called
            Magnify 
            Glorify
            Magnify 

            Me only
            (In the heaven and the earth)
            """;

        var sections = SongImportParser.ParseSections(raw);
        var all = string.Join("\n", sections.Select(s => s.Text));

        Assert.DoesNotContain("Choir", all);
        Assert.DoesNotContain("(X1)", all);
        Assert.DoesNotContain("Me only", all);
        Assert.DoesNotContain("as many times", all);
        Assert.Contains(sections, s => s.SectionType == "bridge" && s.Text.StartsWith("Magnify"));
        Assert.Contains(sections, s => s.Text == "Your words is truth");
    }
}
