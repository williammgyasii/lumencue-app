using ChurchProjection.Core.Models.Content;
using ChurchProjection.Core.Services;
using Xunit;

namespace ChurchProjection.Parsing.Tests;

public class ScriptureCopyTextTests
{
    [Fact]
    public void When_a_verse_is_copied_then_the_clipboard_gets_its_words_and_reference()
    {
        var verse = new ScripturePassage
        {
            Book = "John", Chapter = 1, VerseStart = 2, Translation = "KJV",
            Text = "The same was in the beginning with God.",
        };

        Assert.Equal("\"The same was in the beginning with God.\" — John 1:2 (KJV)", ScriptureCopyText.For(verse));
    }

    [Fact]
    public void When_the_verse_text_has_stray_spaces_or_line_breaks_then_they_are_tidied()
    {
        var verse = new ScripturePassage
        {
            Book = "Psalms", Chapter = 23, VerseStart = 1, Translation = "NIV",
            Text = "  The Lord is my shepherd,\nI lack nothing. ",
        };

        Assert.Equal("\"The Lord is my shepherd, I lack nothing.\" — Psalms 23:1 (NIV)", ScriptureCopyText.For(verse));
    }
}
