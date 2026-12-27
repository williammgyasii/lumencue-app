using System.Text.RegularExpressions;
using ChurchProjection.Core.Models.Content;

namespace ChurchProjection.Core.Services;

/// <summary>The text a verse puts on the clipboard: its words in quotes, then where it's from.</summary>
public static class ScriptureCopyText
{
    public static string For(ScripturePassage verse)
    {
        var words = Regex.Replace(verse.Text, @"\s+", " ").Trim();
        return $"\"{words}\" — {verse.Reference} ({verse.Translation})";
    }
}
