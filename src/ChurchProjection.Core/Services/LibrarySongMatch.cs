using ChurchProjection.Core.Models.Content;

namespace ChurchProjection.Core.Services;

/// <summary>Finds the library's own copy of a song opened from somewhere else (search, the Sunday
/// playlist), so the library list can highlight it.</summary>
public static class LibrarySongMatch
{
    public static Song? Find(IEnumerable<Song> library, Song song)
    {
        if (song.Id > 0)
            return library.FirstOrDefault(s => s.Id == song.Id);

        return library.FirstOrDefault(s =>
            string.Equals(s.Title, song.Title, StringComparison.OrdinalIgnoreCase)
            && string.Equals(s.Artist ?? "", song.Artist ?? "", StringComparison.OrdinalIgnoreCase));
    }
}
