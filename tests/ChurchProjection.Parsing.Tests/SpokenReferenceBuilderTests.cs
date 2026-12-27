using ChurchProjection.Core.Models.Content;
using ChurchProjection.Core.Parsing;
using Xunit;

namespace ChurchProjection.Parsing.Tests;

public class SpokenReferenceBuilderTests
{
    private static (string Book, int Chapter, int VerseStart, int? VerseEnd)? Tup(ScriptureReference? r)
        => r is null ? null : (r.Book, r.Chapter, r.VerseStart, r.VerseEnd);

    // The headline case: the preacher says the book, pauses ~15s, says the chapter, pauses ~15s,
    // then the verse. The builder should surface the whole chapter first, then refine to the verse.
    [Fact]
    public void Assembles_reference_spoken_in_fragments_across_long_pauses()
    {
        var builder = new SpokenReferenceBuilder(TimeSpan.FromSeconds(30));
        var t = DateTimeOffset.UtcNow;

        // Naming the book surfaces its opening verse at once (Matthew 1:1) so the operator can load it
        // immediately and navigate from there as the chapter/verse follow.
        Assert.Equal(("Matthew", 1, 1, (int?)null), Tup(builder.Accept("let's turn to Matthew", t)));

        // ~15s later: "chapter two" → show the whole chapter.
        t = t.AddSeconds(15);
        var afterChapter = builder.Accept("chapter two", t);
        Assert.Equal(("Matthew", 2, 1, ScriptureReference.WholeChapterSentinel), Tup(afterChapter));

        // ~15s later: "verse number three" → refine to Matthew 2:3.
        t = t.AddSeconds(15);
        var afterVerse = builder.Accept("verse number three", t);
        Assert.Equal(("Matthew", 2, 3, (int?)null), Tup(afterVerse));
    }

    [Fact]
    public void Expires_pending_reference_after_the_gap_timeout()
    {
        var builder = new SpokenReferenceBuilder(TimeSpan.FromSeconds(30));
        var t = DateTimeOffset.UtcNow;

        // Naming the book surfaces Matthew 1:1 right away…
        Assert.Equal(("Matthew", 1, 1, (int?)null), Tup(builder.Accept("Matthew", t)));

        // …but the chapter arrives too late — the stale book has expired, so nothing is fabricated.
        t = t.AddSeconds(31);
        Assert.Null(builder.Accept("chapter two", t));
    }

    [Theory]
    [InlineData("let us sing a song unto the Lord")]
    [InlineData("the judges of the land were afraid")]
    [InlineData("the numbers keep growing in this church")]
    [InlineData("it is not my job")]
    [InlineData("And Deacon John is carrying nothing")]
    [InlineData("James and Mark are on the drums today")]
    public void When_a_book_name_is_also_an_everyday_word_then_saying_it_alone_suggests_nothing(string heard)
    {
        var builder = new SpokenReferenceBuilder();

        Assert.Null(builder.Accept(heard, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void When_an_everyday_book_name_is_followed_by_a_chapter_then_the_chapter_is_suggested()
    {
        var builder = new SpokenReferenceBuilder();

        Assert.Equal(("Judges", 6, 1, ScriptureReference.WholeChapterSentinel),
            Tup(builder.Accept("Judges chapter six", DateTimeOffset.UtcNow)));
    }

    [Theory]
    [InlineData("turn to Judges", "Judges")]
    [InlineData("open your Bible to the book of Numbers", "Numbers")]
    [InlineData("let's go to Song of Solomon", "Song of Solomon")]
    [InlineData("turn to John", "John")]
    public void When_the_pastor_says_to_turn_to_an_everyday_book_name_then_its_opening_verse_is_suggested(string heard, string book)
    {
        var builder = new SpokenReferenceBuilder();

        Assert.Equal((book, 1, 1, (int?)null), Tup(builder.Accept(heard, DateTimeOffset.UtcNow)));
    }

    [Fact]
    public void Ignores_bare_numbers_with_no_pending_book()
    {
        var builder = new SpokenReferenceBuilder();
        Assert.Null(builder.Accept("chapter two verse three", DateTimeOffset.UtcNow));
    }

    [Fact]
    public void New_book_restarts_the_pending_reference()
    {
        var builder = new SpokenReferenceBuilder();
        var t = DateTimeOffset.UtcNow;

        Assert.NotNull(builder.Accept("John chapter three", t));
        // Switching books mid-thought drops the old chapter and surfaces the new book's opening verse.
        Assert.Equal(("Romans", 1, 1, (int?)null), Tup(builder.Accept("actually Romans", t.AddSeconds(3))));
        var romans = builder.Accept("chapter eight verse one", t.AddSeconds(6));
        Assert.Equal(("Romans", 8, 1, (int?)null), Tup(romans));
    }

    [Fact]
    public void Refines_a_growing_interim_of_the_same_utterance()
    {
        var builder = new SpokenReferenceBuilder();
        var t = DateTimeOffset.UtcNow;

        Assert.Equal(("John", 1, 1, (int?)null), Tup(builder.Accept("let's go to John", t)));
        Assert.Equal(("John", 3, 1, ScriptureReference.WholeChapterSentinel),
            Tup(builder.Accept("let's go to John chapter three", t.AddMilliseconds(200))));
        Assert.Equal(("John", 3, 16, (int?)null),
            Tup(builder.Accept("let's go to John chapter three verse sixteen", t.AddMilliseconds(400))));
    }

    [Fact]
    public void Handles_a_contiguous_reference_in_a_single_utterance()
    {
        var builder = new SpokenReferenceBuilder();
        var r = builder.Accept("John 3:16", DateTimeOffset.UtcNow);
        Assert.Equal(("John", 3, 16, (int?)null), Tup(r));
    }

    [Fact]
    public void Captures_a_spoken_verse_range_with_to()
    {
        var builder = new SpokenReferenceBuilder();
        var r = builder.Accept("Matthew chapter five verse one to seven", DateTimeOffset.UtcNow);
        Assert.Equal(("Matthew", 5, 1, (int?)7), Tup(r));
    }

    [Fact]
    public void Captures_a_spoken_verse_range_with_through()
    {
        var builder = new SpokenReferenceBuilder();
        var r = builder.Accept("John chapter three verses sixteen through eighteen", DateTimeOffset.UtcNow);
        Assert.Equal(("John", 3, 16, (int?)18), Tup(r));
    }

    [Fact]
    public void Assembles_a_verse_range_spoken_across_pauses()
    {
        var builder = new SpokenReferenceBuilder(TimeSpan.FromSeconds(30));
        var t = DateTimeOffset.UtcNow;

        Assert.Equal(("Romans", 8, 1, ScriptureReference.WholeChapterSentinel),
            Tup(builder.Accept("Romans chapter eight", t)));

        // The verse start arrives first…
        t = t.AddSeconds(10);
        Assert.Equal(("Romans", 8, 28, (int?)null), Tup(builder.Accept("verse twenty eight", t)));

        // …then the range end after a pause.
        t = t.AddSeconds(8);
        Assert.Equal(("Romans", 8, 28, (int?)30), Tup(builder.Accept("to thirty", t)));
    }

    [Fact]
    public void Assembles_a_range_when_the_connector_and_end_arrive_in_separate_utterances()
    {
        var builder = new SpokenReferenceBuilder(TimeSpan.FromSeconds(30));
        var t = DateTimeOffset.UtcNow;

        // Deepgram often finalises "...verse one to" and the trailing number as two segments.
        Assert.Equal(("John", 1, 1, (int?)null), Tup(builder.Accept("John chapter 1 verse 1 to", t)));

        t = t.AddSeconds(1);
        Assert.Equal(("John", 1, 1, (int?)5), Tup(builder.Accept("5", t)));
    }

    [Fact]
    public void When_a_to_in_the_verse_text_follows_the_verse_number_then_no_range_is_built()
    {
        var builder = new SpokenReferenceBuilder(TimeSpan.FromSeconds(30));
        var t = DateTimeOffset.UtcNow;
        builder.Accept("Numbers, chapter one.", t);
        builder.Accept("I'll read from verse one.", t.AddSeconds(3));

        Assert.Equal(("Numbers", 1, 3, (int?)null), Tup(builder.Accept(
            "\"... a census of the whole Israelite community by their clans and families, listing every man by name, one by one.\" Verse three, \"You-\"",
            t)));

        Assert.Null(builder.Accept(
            "You and Aaron are to count according to their divisions. All... Listen now. \"All the men in Israel who are 20 years old or more are able to serve in the army.\" You can be a pastor at 20. The-",
            t.AddSeconds(10)));
        Assert.Null(builder.Accept(
            "the days where they, they, they, they, they ask people to be pastors at 64 is past.",
            t.AddSeconds(20)));
    }

    [Fact]
    public void When_words_come_between_to_and_a_number_then_no_range_is_built()
    {
        var builder = new SpokenReferenceBuilder();
        var r = builder.Accept("Leviticus chapter 27 verse 3 to set the value at 50 shekels", DateTimeOffset.UtcNow);
        Assert.Equal(("Leviticus", 27, 3, (int?)null), Tup(r));
    }

    [Fact]
    public void Reads_a_hyphenated_range_token()
    {
        var builder = new SpokenReferenceBuilder();
        var r = builder.Accept("Genesis 1:1-3", DateTimeOffset.UtcNow);
        Assert.Equal(("Genesis", 1, 1, (int?)3), Tup(r));
    }

    [Fact]
    public void Does_not_re_emit_the_same_reference_twice()
    {
        var builder = new SpokenReferenceBuilder();
        var t = DateTimeOffset.UtcNow;

        Assert.NotNull(builder.Accept("Psalm twenty three", t));
        // Repeating it (a common preacher habit) should not spam a duplicate suggestion.
        Assert.Null(builder.Accept("Psalm twenty three", t.AddSeconds(2)));
    }
}
