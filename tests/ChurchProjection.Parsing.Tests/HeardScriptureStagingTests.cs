using ChurchProjection.Core.Parsing;
using ChurchProjection.Core.Services;
using Xunit;

namespace ChurchProjection.Parsing.Tests;

public class HeardScriptureStagingTests
{
    [Fact]
    public void When_the_pastor_names_a_chapter_and_verse_then_the_scripture_tab_opens_it()
    {
        Assert.True(HeardScriptureStaging.ShouldStage("scripture_reference"));
    }

    [Theory]
    [InlineData("scripture_book")]   // only a book name was heard, so chapter 1 verse 1 is a guess
    [InlineData("scripture_quote")]  // the words sounded like a verse
    [InlineData("fuzzy")]            // a song
    public void When_the_app_is_only_guessing_then_the_scripture_tab_stays_where_it_is(string matchType)
    {
        Assert.False(HeardScriptureStaging.ShouldStage(matchType));
    }

    [Fact]
    public void When_only_a_book_is_named_then_the_builder_says_so()
    {
        var builder = new SpokenReferenceBuilder();

        builder.Accept("let's turn to Isaiah", DateTimeOffset.UtcNow);

        Assert.True(builder.LastWasBookOnly);
    }

    [Fact]
    public void When_a_chapter_follows_the_book_then_it_is_no_longer_a_guess()
    {
        var builder = new SpokenReferenceBuilder();
        var t = DateTimeOffset.UtcNow;

        builder.Accept("let's turn to Isaiah", t);
        builder.Accept("chapter 54", t.AddSeconds(2));

        Assert.False(builder.LastWasBookOnly);
    }

    [Fact]
    public void When_acts_is_just_a_word_then_later_numbers_are_not_glued_onto_it()
    {
        var builder = new SpokenReferenceBuilder();
        var t = DateTimeOffset.UtcNow;

        builder.Accept("Jesus gave us the actual remedy to curb sinful acts. Cut it off.", t);
        var reference = builder.Accept("two or three times I changed my phone", t.AddSeconds(15));

        Assert.Null(reference);
    }

    [Fact]
    public void When_john_the_baptist_is_mentioned_then_no_verse_is_made_up()
    {
        var builder = new SpokenReferenceBuilder();
        var t = DateTimeOffset.UtcNow;

        var first = builder.Accept("one was when John the Baptist spoke about no man can receive anything", t);
        var second = builder.Accept("one more thing, one question", t.AddSeconds(10));

        Assert.Null(first);
        Assert.Null(second);
    }

    [Theory]
    [InlineData("Acts 2 verse 3", "Acts", 2, 3)]
    [InlineData("John chapter 3 verse 16", "John", 3, 16)]
    [InlineData("Mark 5 29", "Mark", 5, 29)]
    public void When_an_everyday_book_word_is_followed_by_numbers_then_it_is_still_read(
        string spoken, string book, int chapter, int verse)
    {
        var builder = new SpokenReferenceBuilder();

        var reference = builder.Accept(spoken, DateTimeOffset.UtcNow);

        Assert.NotNull(reference);
        Assert.Equal(book, reference!.Book);
        Assert.Equal(chapter, reference.Chapter);
        Assert.Equal(verse, reference.VerseStart);
    }
}
