using ChurchProjection.Core.WordStudy;
using Xunit;

namespace ChurchProjection.Parsing.Tests;

public class KjvWordingTests
{
    private const string Isaiah62v6 =
        """\v 6 I have \w set|strong="H6485"\w* \w watchmen|strong="H8104"\w* upon thy \w walls|strong="H2346"\w*, O \w Jerusalem|strong="H3389"\w*, \add which\add* shall \w never|strong="H8548"\w* hold their \w peace|strong="H2814"\w* \w day|strong="H3117"\w* nor \w night|strong="H3915"\w*: ye that make \w mention|strong="H2142"\w* of the \nd \+w LORD|strong="H3068"\+w*\nd*, keep not \w silence|strong="H1824"\w*,\f + \fr 62.6 \ft make…: or, are the \+nd LORD’s\+nd* remembrancers\f*""";

    private const string John3v16 =
        """\v 16 \wj ¶ \+w For|strong="G1063"\+w* \+w God|strong="G2316"\+w* \+w so|strong="G3779"\+w* \+w loved|strong="G0025"\+w* \+w the world|strong="G2889"\+w*, \+w that|strong="G5620"\+w* \+w he gave|strong="G1325"\+w*""";

    private static IReadOnlyList<KjvPhrase> Read(params string[] lines) =>
        KjvUsfm.ReadBook("Isaiah", ["\\c 62", .. lines]).ToList();

    [Fact]
    public void When_Isaiah_62_6_is_read_then_mazkirim_is_worded_ye_that_make_mention()
    {
        var mention = Read(Isaiah62v6).Single(p => p.Strong == "H2142");

        Assert.Equal(("Isaiah", 62, 6, "ye that make mention"), (mention.Book, mention.Chapter, mention.Verse, mention.Phrase));
    }

    [Theory]
    [InlineData("H6485", "I have set")]
    [InlineData("H8104", "watchmen")]
    [InlineData("H2346", "upon thy walls")]
    [InlineData("H2814", "hold their peace")]
    [InlineData("H3068", "of the LORD")]
    [InlineData("H1824", "keep not silence")]
    public void When_a_tagged_word_has_untagged_words_just_before_it_then_they_belong_to_its_wording(string strong, string phrase)
    {
        Assert.Equal(phrase, Read(Isaiah62v6).Single(p => p.Strong == strong).Phrase);
    }

    [Fact]
    public void When_a_verse_has_a_footnote_then_the_footnote_words_are_not_wording()
    {
        Assert.DoesNotContain(Read(Isaiah62v6), p => p.Phrase.Contains("remembrancers"));
    }

    [Fact]
    public void When_Jesus_speaks_then_his_tagged_words_are_read_too()
    {
        var phrases = KjvUsfm.ReadBook("John", ["\\c 3", John3v16]).ToList();

        Assert.Equal("loved", phrases.Single(p => p.Strong == "G0025").Phrase);
        Assert.Equal("he gave", phrases.Single(p => p.Strong == "G1325").Phrase);
        Assert.Equal((3, 16), (phrases[0].Chapter, phrases[0].Verse));
    }

    [Fact]
    public void When_a_verse_continues_on_the_next_line_then_its_words_stay_in_that_verse()
    {
        var phrases = KjvUsfm.ReadBook("Isaiah", ["\\c 62", "\\v 6 I have \\w set|strong=\"H6485\"\\w*", "\\p \\w watchmen|strong=\"H8104\"\\w*", "\\v 7 And \\w give|strong=\"H5414\"\\w*"]).ToList();

        Assert.Equal([6, 6, 7], phrases.Select(p => p.Verse));
    }

    [Fact]
    public void When_the_same_word_comes_twice_in_a_verse_then_each_is_counted_in_order()
    {
        var phrases = KjvUsfm.ReadBook("Isaiah", ["\\c 1", "\\v 1 \\w all|strong=\"H3605\"\\w*, and \\w all|strong=\"H3605\"\\w* night"]).ToList();

        Assert.Equal([1, 2], phrases.Select(p => p.Occurrence));
    }

    [Fact]
    public void When_STEP_words_are_matched_to_the_KJV_then_each_gets_its_KJV_wording_by_number_and_order()
    {
        var kjv = Read(Isaiah62v6);
        var shomerim = new OriginalWord("Isaiah", 62, 6, 5, "שֹׁמְרִים", "shomerim", "watchmen", "H8104H");
        var mazkirim = new OriginalWord("Isaiah", 62, 6, 13, "הַמַּזְכִּרִים", "hamazkirim", "O those [who] cause to remember", "H2142");
        var et = new OriginalWord("Isaiah", 62, 6, 14, "אֶת", "'et-", "<obj.>", "H0853");

        var wording = KjvWording.Match([shomerim, mazkirim, et], kjv);

        Assert.Equal("watchmen", wording[shomerim]);
        Assert.Equal("ye that make mention", wording[mazkirim]);
        Assert.False(wording.ContainsKey(et));
    }

    [Fact]
    public void When_a_word_comes_twice_then_the_second_STEP_word_gets_the_second_KJV_wording()
    {
        var kjv = KjvUsfm.ReadBook("Isaiah", ["\\c 1", "\\v 1 \\w all|strong=\"H3605\"\\w*, and \\w all|strong=\"H3605\"\\w* night"]).ToList();
        var first = new OriginalWord("Isaiah", 1, 1, 1, "כָּל", "kol", "all", "H3605");
        var second = first with { Position = 3 };

        var wording = KjvWording.Match([first, second], kjv);

        Assert.Equal("all", wording[first]);
        Assert.Equal("and all", wording[second]);
    }
}
