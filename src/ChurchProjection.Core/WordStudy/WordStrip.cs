using System.Text.RegularExpressions;

namespace ChurchProjection.Core.WordStudy;

/// <summary>A Hebrew or Greek word shown in a strip under the live verse. <see cref="Phrase"/> is the live
/// verse's own wording for it, to highlight in the verse (null when the live translation has no wording).</summary>
public sealed partial record WordStrip(string Original, string Transliteration, string English, string Root, string? Phrase = null)
{
    public static WordStrip For(VerseWord word, bool kjvLive = false, string? meaning = null)
    {
        var phrase = kjvLive ? word.Kjv : null;
        var root = word.Entry is { } e ? $"from {e.Transliteration}: {(meaning is null ? e.Gloss : WithoutOutlineNumber(meaning))}" : "";
        return new(word.Word.Original, word.Word.Transliteration, phrase ?? word.Word.English, root, phrase);
    }

    /// <summary>The meanings the operator can put on the strip: the short gloss, then each line of the full entry once.</summary>
    public static IReadOnlyList<string> Meanings(VerseWord word)
    {
        if (word.Entry is not { } e) return [];
        var lines = e.Meaning.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(l => WithoutOutlineNumber(l).TrimStart(':', ' '))
            .Where(l => !StemHeading().IsMatch(l));
        return new[] { e.Gloss }.Concat(lines).Where(l => l.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static string WithoutOutlineNumber(string line) => OutlineNumber().Replace(line, "").Trim();

    [GeneratedRegex(@"^\s*\d+[a-z]?\d*[a-z]?\)\s*")]
    private static partial Regex OutlineNumber();

    /// <summary>A line that only names a Hebrew stem ("(Qal)", "(Niphal)") heads the meanings under it.</summary>
    [GeneratedRegex(@"^\([A-Za-z\s]+\)$")]
    private static partial Regex StemHeading();
}
