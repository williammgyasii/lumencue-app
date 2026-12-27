using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace ChurchProjection.Core.WordStudy;

/// <summary>A KJV word or phrase tagged with the Strong's number of the Hebrew or Greek word it translates.</summary>
public sealed record KjvPhrase(string Book, int Chapter, int Verse, int Occurrence, string Strong, string Phrase);

/// <summary>Reads the KJV-with-Strong's USFM files (eBible.org, public domain) into tagged phrases.</summary>
public static partial class KjvUsfm
{
    /// <summary>
    /// Only the tagged word carries a number; the untagged words just before it ("ye that make" before
    /// "mention") are the rest of the KJV's wording for the same Hebrew or Greek word, back to the last
    /// punctuation mark.
    /// </summary>
    public static IEnumerable<KjvPhrase> ReadBook(string book, IEnumerable<string> lines)
    {
        int chapter = 0, verse = 0;
        var text = new StringBuilder();

        foreach (var raw in lines)
        {
            var line = raw.Trim();
            var chapterMatch = ChapterMarker().Match(line);
            if (chapterMatch.Success)
            {
                foreach (var p in ReadVerse(book, chapter, verse, text.ToString())) yield return p;
                text.Clear();
                verse = 0;
                chapter = int.Parse(chapterMatch.Groups[1].Value, CultureInfo.InvariantCulture);
                continue;
            }

            var verseMatch = VerseMarker().Match(line);
            if (verseMatch.Success)
            {
                foreach (var p in ReadVerse(book, chapter, verse, text.ToString())) yield return p;
                text.Clear();
                verse = int.Parse(verseMatch.Groups[1].Value, CultureInfo.InvariantCulture);
                text.Append(line[verseMatch.Length..]);
                continue;
            }

            if (verse > 0) text.Append(' ').Append(ParagraphMarker().Replace(line, ""));
        }

        foreach (var p in ReadVerse(book, chapter, verse, text.ToString())) yield return p;
    }

    private static IEnumerable<KjvPhrase> ReadVerse(string book, int chapter, int verse, string text)
    {
        if (chapter == 0 || verse == 0 || text.Length == 0) yield break;
        text = Footnote().Replace(text, "");

        var seen = new Dictionary<string, int>();
        var gapStart = 0;
        foreach (Match tag in TaggedWord().Matches(text))
        {
            var before = PlainWords(text[gapStart..tag.Index]);
            var lastStop = before.LastIndexOfAny([',', ';', ':', '.', '!', '?', '(', ')']);
            if (lastStop >= 0) before = before[(lastStop + 1)..];
            gapStart = tag.Index + tag.Length;

            var strong = Normalize(tag.Groups[2].Value);
            seen[strong] = seen.GetValueOrDefault(strong) + 1;
            var phrase = Spaces().Replace($"{before} {tag.Groups[1].Value}", " ").Trim();
            yield return new KjvPhrase(book, chapter, verse, seen[strong], strong, phrase);
        }
    }

    private static string PlainWords(string usfm) => AnyMarker().Replace(usfm, " ").Replace("¶", " ");

    /// <summary>"H8104H" and "H8104" name the same word; numbers are compared as four digits.</summary>
    public static string Normalize(string strong)
    {
        var digits = new string(strong.Skip(1).TakeWhile(char.IsDigit).ToArray());
        return digits.Length == 0 ? strong : $"{char.ToUpperInvariant(strong[0])}{int.Parse(digits, CultureInfo.InvariantCulture):D4}";
    }

    [GeneratedRegex(@"^\\c\s+(\d+)")]
    private static partial Regex ChapterMarker();

    [GeneratedRegex(@"^\\v\s+(\d+)\s*")]
    private static partial Regex VerseMarker();

    [GeneratedRegex(@"^\\[a-z]+\d*\s*")]
    private static partial Regex ParagraphMarker();

    [GeneratedRegex(@"\\(f|x)\s.*?\\\1\*")]
    private static partial Regex Footnote();

    [GeneratedRegex(@"\\\+?w\s+([^|\\]+)\|strong=""([HG]\d+[A-Za-z]?)""\\\+?w\*")]
    private static partial Regex TaggedWord();

    [GeneratedRegex(@"\\\+?[a-z]+\d*\*?")]
    private static partial Regex AnyMarker();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();
}

/// <summary>Gives each Hebrew or Greek word of a verse the KJV's wording for it.</summary>
public static class KjvWording
{
    /// <summary>The nth word with a number is matched to the nth KJV phrase with that number; a word the
    /// KJV doesn't translate (the object marker, an untranslated "all") gets no wording.</summary>
    public static IReadOnlyDictionary<OriginalWord, string> Match(IEnumerable<OriginalWord> words, IEnumerable<KjvPhrase> kjv)
    {
        var phrases = kjv.ToDictionary(p => (p.Strong, p.Occurrence), p => p.Phrase);
        var seen = new Dictionary<string, int>();
        var wording = new Dictionary<OriginalWord, string>();
        foreach (var word in words.OrderBy(w => w.Position))
        {
            var strong = KjvUsfm.Normalize(word.Strong);
            seen[strong] = seen.GetValueOrDefault(strong) + 1;
            if (phrases.TryGetValue((strong, seen[strong]), out var phrase)) wording[word] = phrase;
        }
        return wording;
    }
}
