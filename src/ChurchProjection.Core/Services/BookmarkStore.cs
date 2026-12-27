using System.Collections.ObjectModel;
using System.Text.Json;
using ChurchProjection.Core.Models.Content;

namespace ChurchProjection.Core.Services;

/// <summary>Turns the operator's bookmarks into the settings value that keeps them across restarts.</summary>
public static class BookmarkStore
{
    public const string SettingKey = "operator_bookmarks";

    private sealed record Saved(string ContentId, string Title, string Body, string Footer, string MatchType);

    public static string Serialize(IEnumerable<SuggestionItem> bookmarks) =>
        JsonSerializer.Serialize(bookmarks.Select(b => new Saved(b.ContentId, b.Title, b.Body, b.Footer, b.MatchType)));

    /// <summary>The content id names only the verse; the footer carries the translation, so the same
    /// verse in KJV and AMP are two bookmarks.</summary>
    public static bool IsSame(SuggestionItem bookmark, string contentId, string footer) =>
        bookmark.ContentId == contentId
        && string.Equals(bookmark.Footer, footer, StringComparison.OrdinalIgnoreCase);

    /// <summary>A bookmark that was just used goes first, so the verses in play stay at the top.</summary>
    public static void MoveToTop(ObservableCollection<SuggestionItem> bookmarks, SuggestionItem used)
    {
        for (var i = 1; i < bookmarks.Count; i++)
        {
            if (!IsSame(bookmarks[i], used.ContentId, used.Footer)) continue;
            bookmarks.Move(i, 0);
            return;
        }
    }

    /// <summary>Bookmarking a verse puts it first; one already bookmarked moves up instead of being doubled.
    /// Returns true when the verse was not bookmarked before.</summary>
    public static bool AddOrMoveToTop(ObservableCollection<SuggestionItem> bookmarks, SuggestionItem verse)
    {
        if (bookmarks.Any(b => IsSame(b, verse.ContentId, verse.Footer)))
        {
            MoveToTop(bookmarks, verse);
            return false;
        }

        bookmarks.Insert(0, verse);
        return true;
    }

    /// <summary>Lights up the bookmark for the verse on output and moves it first; every other bookmark
    /// goes dark. A null content id (blank, song, note) leaves none lit.</summary>
    public static void MarkLive(ObservableCollection<SuggestionItem> bookmarks, string? contentId, string? footer)
    {
        SuggestionItem? live = null;
        foreach (var bookmark in bookmarks)
        {
            var isLive = contentId is not null && footer is not null && IsSame(bookmark, contentId, footer);
            bookmark.IsLive = isLive;
            if (isLive) live = bookmark;
        }

        var index = live is null ? -1 : bookmarks.IndexOf(live);
        if (index > 0) bookmarks.Move(index, 0);
    }

    public static List<SuggestionItem> Parse(string? saved)
    {
        if (string.IsNullOrWhiteSpace(saved)) return [];
        try
        {
            return (JsonSerializer.Deserialize<List<Saved>>(saved) ?? [])
                .Select(b => new SuggestionItem
                {
                    ContentId = b.ContentId,
                    Title = b.Title,
                    Body = b.Body,
                    Footer = b.Footer,
                    Score = 1.0,
                    MatchType = b.MatchType,
                    IsBookmarked = true,
                })
                .ToList();
        }
        catch (JsonException)
        {
            return [];
        }
    }
}
