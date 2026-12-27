using ChurchProjection.Core.Models.Content;
using ChurchProjection.Core.Services;
using Xunit;

namespace ChurchProjection.Parsing.Tests;

public class BookmarkStoreTests
{
    private static SuggestionItem Verse(string reference, string text, string translation = "KJV") => new()
    {
        ContentId = $"scripture:{reference}",
        Title = reference,
        Body = text,
        Footer = $"{reference} ({translation})",
        Score = 1.0,
        MatchType = "scripture_reference",
        IsBookmarked = true,
    };

    [Fact]
    public void When_bookmarks_are_saved_and_loaded_then_the_same_verses_come_back_in_the_same_order()
    {
        var saved = BookmarkStore.Serialize([
            Verse("Hebrews 4:12", "For the word of God is quick, and powerful"),
            Verse("Isaiah 54:2", "Enlarge the place of thy tent"),
        ]);

        var loaded = BookmarkStore.Parse(saved);

        Assert.Equal(["Hebrews 4:12", "Isaiah 54:2"], loaded.Select(b => b.Title));
        Assert.Equal("scripture:Isaiah 54:2", loaded[1].ContentId);
        Assert.Equal("Enlarge the place of thy tent", loaded[1].Body);
        Assert.Equal("Isaiah 54:2 (KJV)", loaded[1].Footer);
        Assert.Equal("scripture_reference", loaded[1].MatchType);
        Assert.All(loaded, b => Assert.True(b.IsBookmarked));
    }

    [Fact]
    public void When_a_bookmark_is_sent_live_then_it_moves_to_the_top_and_the_rest_keep_their_order()
    {
        var bookmarks = new System.Collections.ObjectModel.ObservableCollection<SuggestionItem>
        {
            Verse("Hebrews 4:12", "a"), Verse("Isaiah 54:2", "b"), Verse("John 14:30", "c"),
        };

        BookmarkStore.MoveToTop(bookmarks, Verse("John 14:30", "c"));

        Assert.Equal(["John 14:30", "Hebrews 4:12", "Isaiah 54:2"], bookmarks.Select(b => b.Title));
    }

    [Theory]
    [InlineData("Hebrews 4:12")] // already on top
    [InlineData("Psalms 23:1")]  // a suggestion that isn't bookmarked
    public void When_the_verse_is_already_first_or_not_bookmarked_then_the_list_is_untouched(string reference)
    {
        var bookmarks = new System.Collections.ObjectModel.ObservableCollection<SuggestionItem>
        {
            Verse("Hebrews 4:12", "a"), Verse("Isaiah 54:2", "b"),
        };
        var changes = 0;
        bookmarks.CollectionChanged += (_, _) => changes++;

        BookmarkStore.MoveToTop(bookmarks, Verse(reference, "x"));

        Assert.Equal(0, changes);
    }

    [Fact]
    public void When_Isaiah_62_8_is_bookmarked_again_then_it_comes_to_the_top_without_a_second_copy()
    {
        var bookmarks = new System.Collections.ObjectModel.ObservableCollection<SuggestionItem>
        {
            Verse("Psalms 52:8", "But I am like a green olive tree"),
            Verse("Isaiah 62:8", "The LORD hath sworn by his right hand"),
        };

        var added = BookmarkStore.AddOrMoveToTop(bookmarks, Verse("Isaiah 62:8", "The LORD hath sworn by his right hand"));

        Assert.False(added);
        Assert.Equal(["Isaiah 62:8", "Psalms 52:8"], bookmarks.Select(b => b.Title));
    }

    [Fact]
    public void When_a_new_verse_is_bookmarked_then_it_goes_on_top()
    {
        var bookmarks = new System.Collections.ObjectModel.ObservableCollection<SuggestionItem> { Verse("Psalms 52:8", "But I am") };

        var added = BookmarkStore.AddOrMoveToTop(bookmarks, Verse("Isaiah 62:8", "The LORD hath sworn"));

        Assert.True(added);
        Assert.Equal(["Isaiah 62:8", "Psalms 52:8"], bookmarks.Select(b => b.Title));
    }

    [Fact]
    public void When_James_5_1_is_bookmarked_in_KJV_and_AMP_then_they_are_two_different_bookmarks()
    {
        var kjv = Verse("James 5:1", "Go to now, ye rich men");
        var amp = Verse("James 5:1", "Come now, you rich [who lack true faith]", "AMP");

        Assert.False(BookmarkStore.IsSame(kjv, amp.ContentId, amp.Footer));
        Assert.True(BookmarkStore.IsSame(kjv, kjv.ContentId, "james 5:1 (kjv)"));
    }

    [Fact]
    public void When_the_AMP_bookmark_is_sent_live_then_only_the_AMP_one_moves_to_the_top()
    {
        var bookmarks = new System.Collections.ObjectModel.ObservableCollection<SuggestionItem>
        {
            Verse("Hebrews 4:12", "a"), Verse("James 5:1", "kjv"), Verse("James 5:1", "amp", "AMP"),
        };

        BookmarkStore.MoveToTop(bookmarks, Verse("James 5:1", "amp", "AMP"));

        Assert.Equal(["James 5:1 (AMP)", "Hebrews 4:12 (KJV)", "James 5:1 (KJV)"], bookmarks.Select(b => b.Footer));
    }

    [Theory]
    [InlineData("James 5:1 (AMP)", "James 5:1 (AMP)")] // translation saved with the verse
    [InlineData("", "James 5:1")]                       // older bookmark saved without one
    public void When_a_bookmark_is_shown_then_its_label_names_the_translation_when_known(string footer, string label)
    {
        var bookmark = new SuggestionItem { ContentId = "scripture:James:5:1", Title = "James 5:1", Footer = footer };

        Assert.Equal(label, bookmark.ReferenceLabel);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not json")]
    public void When_nothing_usable_was_saved_then_there_are_no_bookmarks(string? saved)
    {
        Assert.Empty(BookmarkStore.Parse(saved));
    }

    [Fact]
    public void When_a_bookmarked_verse_goes_live_then_it_moves_to_the_top_and_shows_live()
    {
        var bookmarks = new System.Collections.ObjectModel.ObservableCollection<SuggestionItem>
        {
            Verse("Hosea 10:12", "Sow to yourselves in righteousness"),
            Verse("Isaiah 59:19", "When the enemy shall come in like a flood"),
        };

        BookmarkStore.MarkLive(bookmarks, "scripture:Isaiah 59:19", "Isaiah 59:19 (KJV)");

        Assert.Equal("Isaiah 59:19", bookmarks[0].Title);
        Assert.True(bookmarks[0].IsLive);
        Assert.False(bookmarks[1].IsLive);
    }

    [Fact]
    public void When_the_next_verse_goes_live_then_the_old_bookmark_stops_showing_live()
    {
        var bookmarks = new System.Collections.ObjectModel.ObservableCollection<SuggestionItem>
        {
            Verse("Hosea 10:12", "Sow to yourselves in righteousness"),
            Verse("Isaiah 59:19", "When the enemy shall come in like a flood"),
        };
        BookmarkStore.MarkLive(bookmarks, "scripture:Isaiah 59:19", "Isaiah 59:19 (KJV)");

        BookmarkStore.MarkLive(bookmarks, "scripture:Genesis 1:27", "Genesis 1:27 (KJV)");

        Assert.All(bookmarks, b => Assert.False(b.IsLive));
        Assert.Equal("Isaiah 59:19", bookmarks[0].Title);
    }

    [Fact]
    public void When_the_screen_is_blanked_then_no_bookmark_shows_live()
    {
        var bookmarks = new System.Collections.ObjectModel.ObservableCollection<SuggestionItem>
        {
            Verse("Hosea 10:12", "Sow to yourselves in righteousness"),
        };
        BookmarkStore.MarkLive(bookmarks, "scripture:Hosea 10:12", "Hosea 10:12 (KJV)");

        BookmarkStore.MarkLive(bookmarks, null, null);

        Assert.False(bookmarks[0].IsLive);
    }

    [Fact]
    public void When_the_same_verse_goes_live_in_another_translation_then_the_kjv_bookmark_does_not_light_up()
    {
        var bookmarks = new System.Collections.ObjectModel.ObservableCollection<SuggestionItem>
        {
            Verse("Hosea 10:12", "Sow to yourselves in righteousness"),
            Verse("Isaiah 59:19", "When the enemy shall come in like a flood"),
        };

        BookmarkStore.MarkLive(bookmarks, "scripture:Isaiah 59:19", "Isaiah 59:19 (NLT)");

        Assert.All(bookmarks, b => Assert.False(b.IsLive));
        Assert.Equal("Hosea 10:12", bookmarks[0].Title);
    }
}
