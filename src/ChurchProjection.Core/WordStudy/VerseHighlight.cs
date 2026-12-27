using System.Text.RegularExpressions;

namespace ChurchProjection.Core.WordStudy;

/// <summary>Where the strip's word sits in the live verse, so the verse can highlight it.</summary>
public static class VerseHighlight
{
    /// <summary>The first whole-word match, allowing any spacing or line break between the words.</summary>
    public static (int Start, int Length)? Find(string verse, string? phrase)
    {
        var words = (phrase ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0) return null;
        var pattern = $@"\b{string.Join(@"\s+", words.Select(Regex.Escape))}\b";
        var match = Regex.Match(verse, pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        return match.Success ? (match.Index, match.Length) : null;
    }
}
