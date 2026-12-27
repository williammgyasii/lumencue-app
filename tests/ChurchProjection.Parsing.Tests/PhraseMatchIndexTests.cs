using ChurchProjection.Core.Services;
using Xunit;

namespace ChurchProjection.Parsing.Tests;

public class PhraseMatchIndexTests
{
    private static readonly (string Id, string Text)[] Verses =
    [
        ("Isaiah 54:1", "Sing, O barren, thou that didst not bear; break forth into singing, and cry aloud, thou that didst not travail with child: for more are the children of the desolate than the children of the married wife, saith the LORD."),
        ("Isaiah 54:2", "Enlarge the place of thy tent, and let them stretch forth the curtains of thine habitations: spare not, lengthen thy cords, and strengthen thy stakes;"),
        ("Isaiah 54:3", "For thou shalt break forth on the right hand and on the left; and thy seed shall inherit the Gentiles, and make the desolate cities to be inhabited."),
        ("Psalms 126:2", "Then was our mouth filled with laughter, and our tongue with singing: then said they among the heathen, The LORD hath done great things for them."),
        ("Psalms 126:3", "The LORD hath done great things for us; whereof we are glad."),
        ("Galatians 4:27", "For it is written, Rejoice, thou barren that bearest not; break forth and cry, thou that travailest not: for the desolate hath many more children than she which hath an husband."),
        ("Genesis 22:1", "And it came to pass after these things, that God did tempt Abraham, and said unto him, Abraham: and he said, Behold, here I am."),
        ("John 12:31", "Now is the judgment of this world: now shall the prince of this world be cast out."),
        ("John 14:30", "Hereafter I will not talk much with you: for the prince of this world cometh, and hath nothing in me."),
        ("John 16:11", "Of judgment, because the prince of this world is judged."),
        ("Exodus 4:1", "And Moses answered and said, But, behold, they will not believe me, nor hearken unto my voice: for they will say, The LORD hath not appeared unto thee."),
        .. CommonOpenings(),
    ];

    // The Bible repeats "And the LORD said unto Moses" hundreds of times, so hearing it says nothing
    // about which verse is meant.
    private static IEnumerable<(string Id, string Text)> CommonOpenings() =>
        Enumerable.Range(1, 40).Select(i =>
            ($"Leviticus {i}:1", $"And the LORD said unto Moses, Speak unto the children of Israel about offering number {i}."));

    private static readonly PhraseMatchIndex VerseIndex = PhraseMatchIndex.Build(Verses);

    [Fact]
    public void When_the_pastor_reads_a_verse_without_naming_it_then_that_verse_is_found()
    {
        var matches = VerseIndex.Match(
            "and let them stretch forth the curtains of thy habitations. The Lord said, Spare not, lengthen thy cords, and strengthen thy stakes, for");

        Assert.Equal("Isaiah 54:2", matches[0].Id);
    }

    [Fact]
    public void When_a_word_is_misheard_then_the_verse_is_still_found()
    {
        var matches = VerseIndex.Match("The Lord had done great things for us, whereof we are glad.");

        Assert.Equal("Psalms 126:3", matches[0].Id);
    }

    [Fact]
    public void When_a_reading_runs_across_two_verses_then_both_are_found()
    {
        var matches = VerseIndex.Match(
            "then said they, among the heathen, the Lord had done great things for them. The Lord had done great things for us, whereof we are glad.");

        var ids = matches.Select(m => m.Id).ToList();
        Assert.Contains("Psalms 126:2", ids);
        Assert.Contains("Psalms 126:3", ids);
    }

    [Fact]
    public void When_half_a_verse_is_quoted_in_the_middle_of_preaching_then_the_verse_is_found()
    {
        var matches = VerseIndex.Match(
            "where are the flies going to go to? Same place. Right? So Jesus said, \"The prince of this world cometh, but he had nothing in me.\" There is always something that brings the devil.");

        Assert.Equal("John 14:30", matches[0].Id);
    }

    [Fact]
    public void When_a_verse_is_read_then_another_verse_that_echoes_it_ranks_below()
    {
        var matches = VerseIndex.Match(
            "Sing, O barren woman, thou that didst not bear, break forth into singing, and cry aloud, thou that did not travail with child");

        Assert.Equal("Isaiah 54:1", matches[0].Id);
    }

    [Fact]
    public void When_only_a_common_bible_phrase_is_heard_then_nothing_is_suggested()
    {
        Assert.Empty(VerseIndex.Match("and the Lord said unto Moses"));
    }

    [Fact]
    public void When_only_a_few_words_line_up_then_nothing_is_suggested()
    {
        Assert.Empty(VerseIndex.Match("God has done great things in this church"));
    }

    [Fact]
    public void When_nothing_has_been_heard_then_nothing_is_suggested()
    {
        Assert.Empty(VerseIndex.Match(""));
    }

    [Fact]
    public void When_matches_are_returned_then_the_score_is_between_zero_and_one()
    {
        var matches = VerseIndex.Match("The Lord had done great things for us, whereof we are glad.");

        Assert.All(matches, m => Assert.InRange(m.Score, 0.0, 1.0));
    }

    // Every three words of Psalm 23:1 also appear in some other verse, so no part of it is rare,
    // and 2 Timothy 2:19 quotes a line whose words echo Psalm 1:6, Nahum 1:7 and others.
    private static readonly PhraseMatchIndex FamousLinesIndex = PhraseMatchIndex.Build(
    [
        ("Psalms 23:1", "The LORD is my shepherd; I shall not want."),
        ("Psalms 27:1", "The LORD is my light and my salvation; whom shall I fear?"),
        ("Psalms 28:7", "The LORD is my strength and my shield; my heart trusted in him."),
        ("Psalms 18:2", "The LORD is my rock, and my fortress, and my deliverer."),
        ("Isaiah 44:28", "That saith of Cyrus, He is my shepherd, and shall perform all my pleasure."),
        ("Psalms 23:2", "You are my shepherd, I lack nothing; you have bedded me down in lush meadows."),
        ("Psalms 23:3", "Be my shepherd I pray; true to your word, you let me catch my breath."),
        ("Psalms 23:4", "With you as my shepherd I shall not be afraid when the way goes through Death Valley."),
        ("Psalms 118:17", "I shall not die, but live, and declare the works of the LORD."),
        ("Psalms 34:10", "The young lions do lack, and suffer hunger: but they that seek the LORD shall not want any good thing."),
        ("Deuteronomy 15:4", "Save when there shall be no poor among you; the poor shall not want in the land."),
        ("2 Timothy 2:19", "Nevertheless the foundation of God standeth sure, having this seal, The Lord knoweth them that are his. And, Let every one that nameth the name of Christ depart from iniquity."),
        ("Psalms 1:6", "For the LORD knoweth the way of the righteous: but the way of the ungodly shall perish."),
        ("Psalms 94:11", "The LORD knoweth the thoughts of man, that they are vanity."),
        ("Nahum 1:7", "The LORD is good, a strong hold in the day of trouble; and he knoweth them that trust in him."),
        ("Romans 8:28", "And we know that all things work together for good to them that love God, to them that are the called according to his purpose."),
        ("Psalms 37:28", "For the LORD loveth judgment, and forsaketh not them that are his saints; they are preserved for ever."),
        ("Numbers 16:5", "Even to morrow the LORD will shew who are his, and who is holy; even them that are his will he cause to come near."),
        .. CommonOpenings(),
    ]);

    [Fact]
    public void When_a_short_famous_verse_is_quoted_whole_then_it_is_found()
    {
        var matches = FamousLinesIndex.Match(
            "For example, David wrote a psalm, said, \"The Lord is my shepherd, I shall not want.\" Nobody gave it to him.");

        Assert.Equal("Psalms 23:1", matches[0].Id);
    }

    [Fact]
    public void When_a_line_inside_a_long_verse_is_quoted_word_for_word_then_the_verse_is_found()
    {
        var matches = FamousLinesIndex.Match(
            "For the Lord knoweth them that are His. The Lord knoweth them that are His. So those are Psalms, all right?");

        Assert.Equal("2 Timothy 2:19", matches[0].Id);
    }

    [Fact]
    public void When_only_part_of_a_short_verse_is_said_then_nothing_is_suggested()
    {
        Assert.Empty(FamousLinesIndex.Match("You know my shepherd, I shall not be moved by this"));
    }

    private static readonly PhraseMatchIndex SongIndex = PhraseMatchIndex.Build(
    [
        ("song:living-god", "You are the living God\nMighty in battle, the King of glory\nYou reign forever"),
        ("song:great-are-you", "Great are you Lord\nYour love is great\nWe lift your name on high"),
        ("song:god-of-love", "God of love, Lord you are good\nYour mercy endures\nWe give you praise"),
        ("song:goodness", "All my life you have been faithful\nAll my life you have been so so good"),
    ]);

    [Fact]
    public void When_a_line_of_a_song_is_sung_then_that_song_is_found()
    {
        var matches = SongIndex.Match("mighty in battle the king of glory");

        Assert.Equal("song:living-god", matches[0].Id);
    }

    [Fact]
    public void When_the_pastor_speaks_in_everyday_worship_words_then_no_song_is_suggested()
    {
        Assert.Empty(SongIndex.Match("the Lord is good and his love is great, God is great, give him praise"));
    }
}
