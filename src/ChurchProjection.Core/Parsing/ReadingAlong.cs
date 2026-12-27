using ChurchProjection.Core.Models.Content;

namespace ChurchProjection.Core.Parsing;

/// <summary>
/// While the preacher reads through a passage ("Verse 2… Verse 3…"), a chapter he only mentioned in
/// passing must not steal those verses from the chapter on screen.
/// </summary>
public static class ReadingAlong
{
    public static ScriptureReference Resolve(ScriptureReference heard, bool verseWasLoose, ScriptureReference? live)
    {
        if (!verseWasLoose || live is null) return heard;
        if (!string.Equals(heard.Book, live.Book, StringComparison.OrdinalIgnoreCase)) return heard;
        return heard with { Chapter = live.Chapter };
    }
}
