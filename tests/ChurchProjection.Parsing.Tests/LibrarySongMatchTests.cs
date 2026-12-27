using ChurchProjection.Core.Models.Content;
using ChurchProjection.Core.Services;
using Xunit;

namespace ChurchProjection.Parsing.Tests;

public class LibrarySongMatchTests
{
    private static readonly List<Song> Library =
    [
        new() { Id = 177, Title = "LORD I LIFT YOUR NAME" },
        new() { Id = 178, Title = "LORD ETERNAL", Artist = "Loveworld Singers" },
    ];

    [Fact]
    public void When_a_song_opened_from_search_is_in_the_library_then_the_library_copy_is_picked()
    {
        var fromSearch = new Song { Id = 178, Title = "LORD ETERNAL" };

        Assert.Same(Library[1], LibrarySongMatch.Find(Library, fromSearch));
    }

    [Fact]
    public void When_the_song_has_no_id_yet_then_it_is_matched_by_title_and_artist()
    {
        var unsaved = new Song { Title = "lord eternal", Artist = "Loveworld Singers" };

        Assert.Same(Library[1], LibrarySongMatch.Find(Library, unsaved));
    }

    [Fact]
    public void When_the_song_is_not_in_the_library_then_nothing_is_picked()
    {
        Assert.Null(LibrarySongMatch.Find(Library, new Song { Id = 999, Title = "Way Maker" }));
    }
}
