using ChurchProjection.Core.Models.Content;
using Xunit;

namespace ChurchProjection.Parsing.Tests;

public class SongListOrderTests
{
    private static Song At(string title, int minute) =>
        new() { Title = title, UpdatedAt = new DateTime(2026, 12, 18, 10, minute, 0, DateTimeKind.Utc) };

    [Fact]
    public void When_a_song_was_just_created_or_saved_then_it_is_first()
    {
        var ordered = SongListOrder.NewestFirst([At("Amazing Grace", 1), At("Your Word Is Truth", 30), At("Blessed Assurance", 5)]);

        Assert.Equal(["Your Word Is Truth", "Blessed Assurance", "Amazing Grace"], ordered.Select(s => s.Title));
    }

    [Fact]
    public void When_two_songs_were_saved_at_the_same_time_then_they_are_alphabetical()
    {
        var ordered = SongListOrder.NewestFirst([At("Zion", 1), At("Abba", 1)]);

        Assert.Equal(["Abba", "Zion"], ordered.Select(s => s.Title));
    }
}
