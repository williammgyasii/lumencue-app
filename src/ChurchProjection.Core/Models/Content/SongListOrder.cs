namespace ChurchProjection.Core.Models.Content;

/// <summary>Song lists show the most recently created or saved song first, then A–Z.</summary>
public static class SongListOrder
{
    public static List<Song> NewestFirst(IEnumerable<Song> songs) =>
        songs.OrderByDescending(s => s.UpdatedAt)
            .ThenBy(s => s.Title, StringComparer.OrdinalIgnoreCase)
            .ToList();
}
