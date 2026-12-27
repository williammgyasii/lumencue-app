using ChurchProjection.Core.Models.Content;

namespace ChurchProjection.Core.Services;

/// <summary>
/// Duplicates or removes a song section in place, resequencing <see cref="SongSection.SectionOrder"/>
/// so the song reloads in the order the operator sees. A song always keeps at least one section.
/// </summary>
public static class SongSlideEdit
{
    public static SongSection Duplicate(IList<SongSection> sections, SongSection section)
        => SongSlideInsert.After(sections, section, section.SectionType, section.Text);

    public static bool Remove(IList<SongSection> sections, SongSection section)
    {
        if (sections.Count <= 1 || !sections.Remove(section)) return false;

        for (var i = 0; i < sections.Count; i++)
            sections[i].SectionOrder = i + 1;
        return true;
    }
}
