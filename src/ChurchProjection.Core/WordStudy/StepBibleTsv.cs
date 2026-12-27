using System.Text.RegularExpressions;
using ChurchProjection.Core.Bible;

namespace ChurchProjection.Core.WordStudy;

/// <summary>
/// Reads STEPBible's tab-separated word lists (TAHOT Hebrew OT, TAGNT Greek NT) and brief lexicons
/// (TBESH, TBESG). Data © STEP Bible (www.STEPBible.org), CC BY 4.0.
/// </summary>
public static partial class StepBibleTsv
{
    // "Isa.62.6#05=L" or "Psa.51.1(51.3)#01=L": English numbering first, Hebrew numbering in brackets.
    [GeneratedRegex(@"^([1-3][A-Z][a-z]|[A-Z][a-z]{2})\.(\d+)\.(\d+)(?:\([^)]*\))?#(\d+)=(\w+)$")]
    private static partial Regex WordRef();

    [GeneratedRegex(@"\{(H\d+[A-Za-z]?)\}")]
    private static partial Regex RootStrong();

    [GeneratedRegex(@"^(.+?)\s*\((.+)\)$")]
    private static partial Regex GreekWithTransliteration();

    public static OriginalWord? TryParseWord(string? line)
    {
        if (string.IsNullOrEmpty(line)) return null;
        var fields = line.Split('\t');
        if (fields.Length < 5) return null;

        var reference = WordRef().Match(fields[0]);
        if (!reference.Success) return null;
        if (!BibleBooks.IdToName.TryGetValue(reference.Groups[1].Value, out var book)) return null;

        var chapter = int.Parse(reference.Groups[2].Value);
        var verse = int.Parse(reference.Groups[3].Value);
        var position = int.Parse(reference.Groups[4].Value);
        var editions = reference.Groups[5].Value;

        return fields[3].StartsWith('G')
            ? GreekWord(fields, editions, book, chapter, verse, position)
            : HebrewWord(fields, editions, book, chapter, verse, position);
    }

    private static OriginalWord? HebrewWord(string[] f, string type, string book, int chapter, int verse, int position)
    {
        // K is the written form where the read form (Q) is a different word; keep only what is read.
        if (type == "K") return null;
        var strong = RootStrong().Match(f[4]);
        if (!strong.Success) return null;

        return new OriginalWord(book, chapter, verse, position,
            Original: JoinParts(f[1]),
            Transliteration: JoinParts(f[2]).Replace(".", "").ToLowerInvariant(),
            English: Regex.Replace(f[3].Replace("/", " "), @"\s+", " ").Trim(),
            Strong: strong.Groups[1].Value);
    }

    private static OriginalWord? GreekWord(string[] f, string editions, string book, int chapter, int verse, int position)
    {
        // N = Nestle-Aland, K = the Greek behind the KJV; words only in minor editions are left out.
        if (!editions.Contains('N') && !editions.Contains('K')) return null;
        var word = GreekWithTransliteration().Match(f[1].Trim());
        var strong = f[3].Split('=')[0];

        return new OriginalWord(book, chapter, verse, position,
            Original: WithoutPunctuation(word.Success ? word.Groups[1].Value : f[1]),
            Transliteration: word.Success ? word.Groups[2].Value : "",
            English: WithoutPunctuation(f[2]),
            Strong: strong);
    }

    private static string JoinParts(string text) => text.Replace("/", "").Replace("\\", "");

    private static string WithoutPunctuation(string text) => text.Trim().TrimEnd(',', '.', ';', ':', '·', '!', '?').Trim();

    public static LexiconEntry? TryParseLexicon(string? line)
    {
        if (string.IsNullOrEmpty(line)) return null;
        var f = line.Split('\t');
        if (f.Length < 7 || f[0].Length < 2 || f[0][0] is not ('H' or 'G') || !char.IsDigit(f[0][1])) return null;

        var strong = f[1].Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        if (string.IsNullOrEmpty(strong)) return null;

        return new LexiconEntry(strong, f[3].Trim(), f[4].Replace(".", "").Trim(), f[6].Trim(),
            f.Length > 7 ? PlainMeaning(f[7]) : "");
    }

    private static string PlainMeaning(string html)
    {
        var text = LineBreakTag().Replace(html, "\n");
        text = System.Net.WebUtility.HtmlDecode(AnyTag().Replace(text, "")).Replace("__", "");
        return string.Join('\n', text.Split('\n')
            .Select(l => Spaces().Replace(l, " ").Trim())
            .Where(l => l.Length > 0));
    }

    [GeneratedRegex(@"<br\s*/?>", RegexOptions.IgnoreCase)]
    private static partial Regex LineBreakTag();

    [GeneratedRegex(@"<[^>]*>")]
    private static partial Regex AnyTag();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();
}
