using ChurchProjection.Core.Models.Content;
using ChurchProjection.Core.Parsing;
using Xunit;

namespace ChurchProjection.Parsing.Tests;

public class ReadingAlongTests
{
    private const string GenesisReading =
        "So go back to Genesis chapter 2, verse 1. I'll show you there. I thought in Genesis chapter 1, " +
        "everything had been created already. Thus the heavens and the earth were finished. Verse 2, " +
        "And on the seventh day, God ended his work";

    [Fact]
    public void When_a_verse_is_read_out_long_after_a_passing_chapter_mention_then_it_is_marked_loose()
    {
        var builder = new SpokenReferenceBuilder();

        var reference = builder.Accept(GenesisReading, DateTimeOffset.UtcNow);

        Assert.NotNull(reference);
        Assert.Equal(1, reference!.Chapter);
        Assert.Equal(2, reference.VerseStart);
        Assert.True(builder.LastVerseWasLoose);
    }

    [Fact]
    public void When_the_window_scanner_reads_the_genesis_passage_then_it_never_makes_chapter_1_verse_2()
    {
        var refs = ScriptureReferenceParser.ExtractFromSpoken(GenesisReading);

        Assert.DoesNotContain(refs, r => r.Chapter == 1 && r.VerseStart == 2);
    }

    [Theory]
    [InlineData("Genesis chapter 1 verse 3")]
    [InlineData("Genesis 1 3")]
    [InlineData("in Genesis 1 verse 3 it says")]
    public void When_the_verse_comes_right_after_the_chapter_then_it_is_not_loose(string spoken)
    {
        var builder = new SpokenReferenceBuilder();

        builder.Accept(spoken, DateTimeOffset.UtcNow);

        Assert.False(builder.LastVerseWasLoose);
    }

    [Fact]
    public void When_I_have_set_watchmen_is_preached_then_no_Isaiah_reference_is_built()
    {
        var builder = new SpokenReferenceBuilder();

        var reference = builder.Accept(
            "I have set watchmen. So you know what? I'm going to show you one of the things I did.",
            DateTimeOffset.UtcNow);

        Assert.Null(reference);
    }

    [Fact]
    public void When_the_pastor_turns_to_a_chapter_and_then_gives_the_verse_then_it_is_not_loose()
    {
        var builder = new SpokenReferenceBuilder();
        var t = DateTimeOffset.UtcNow;

        builder.Accept("turn with me to Genesis chapter 2.", t);
        builder.Accept("Verse four.", t.AddSeconds(3));

        Assert.False(builder.LastVerseWasLoose);
    }

    [Fact]
    public void When_a_loose_verse_is_heard_while_the_same_book_is_on_screen_then_it_follows_the_screen()
    {
        var heard = new ScriptureReference("Genesis", 1, 3, null);
        var live = new ScriptureReference("Genesis", 2, 2, null);

        var resolved = ReadingAlong.Resolve(heard, verseWasLoose: true, live);

        Assert.Equal(new ScriptureReference("Genesis", 2, 3, null), resolved);
    }

    [Theory]
    [InlineData(false, "Genesis")] // "Genesis chapter 1 verse 3" said plainly
    [InlineData(true, "Exodus")]   // a different book is on screen
    public void When_the_verse_was_named_plainly_or_another_book_is_live_then_it_is_kept(bool loose, string liveBook)
    {
        var heard = new ScriptureReference("Genesis", 1, 3, null);

        var resolved = ReadingAlong.Resolve(heard, loose, new ScriptureReference(liveBook, 2, 2, null));

        Assert.Equal(heard, resolved);
    }

    [Fact]
    public void When_nothing_is_on_screen_then_the_heard_verse_is_kept()
    {
        var heard = new ScriptureReference("Genesis", 1, 3, null);

        Assert.Equal(heard, ReadingAlong.Resolve(heard, verseWasLoose: true, live: null));
    }

    [Theory]
    [InlineData("God knows that the message of the gospel was to bring us a change on the inside, and go into eternity or to go to be with the Lord.")]
    [InlineData("the message of the cross is foolishness to them that perish")]
    [InlineData("I want to give you the message God gave me")]
    public void When_the_message_is_just_preached_about_then_the_translation_does_not_change(string spoken)
    {
        Assert.Null(SpokenTranslationParser.TryParse(spoken));
    }

    [Theory]
    [InlineData("can you read it in the Message")]
    [InlineData("let's see it from the Message")]
    [InlineData("give me the message version")]
    [InlineData("put it in the message translation please")]
    public void When_the_message_is_asked_for_then_the_translation_changes(string spoken)
    {
        Assert.Equal("MSG", SpokenTranslationParser.TryParse(spoken)?.Code);
    }

    [Theory]
    [InlineData("There is a version called AMPC, that is Amplified Classic. AMPC.", "AMPC")]
    [InlineData("AMPC, James chapter five, verse 16 says", "AMPC")]
    [InlineData("read it in the amplified classic", "AMPC")]
    [InlineData("give me the amplified", "AMP")]
    public void When_the_amplified_classic_is_asked_for_then_it_is_not_mistaken_for_the_amplified(string spoken, string code)
    {
        Assert.Equal(code, SpokenTranslationParser.TryParse(spoken)?.Code);
    }
}
