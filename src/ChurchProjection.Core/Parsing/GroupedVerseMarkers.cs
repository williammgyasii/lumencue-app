using System.Text.RegularExpressions;

namespace ChurchProjection.Core.Parsing;

/// <summary>
/// Verse markers inside paraphrase text (MSG): "[2-5a]", "[5b-6]", "[7]". A half-verse letter means
/// the verse is shared with the next block; the verse stays with the block it starts in.
/// </summary>
public static partial class GroupedVerseMarkers
{
    public readonly record struct VerseText(int Verse, string Text);

    private const int MaxGroupSpan = 50;

    [GeneratedRegex(@"\[(\d+)[a-z]?(?:-(\d+)[a-z]?)?\]")]
    private static partial Regex MarkerRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRegex();

    public static Regex Marker => MarkerRegex();

    public static bool HasMarkers(string text) => MarkerRegex().IsMatch(text);

    public static (int Start, int End) Span(Match marker)
    {
        var start = int.Parse(marker.Groups[1].Value);
        var end = marker.Groups[2].Success && int.TryParse(marker.Groups[2].Value, out var e)
            && e >= start && e - start <= MaxGroupSpan
                ? e
                : start;
        return (start, end);
    }

    /// <summary>
    /// Splits a chapter's rows whose text still holds markers, so each verse gets only its own block.
    /// The text before the first marker stays with the rows that held it; a verse that already has a
    /// clean row of its own is never overwritten.
    /// </summary>
    public static IReadOnlyList<VerseText> Repair(IReadOnlyList<VerseText> chapter)
    {
        if (!chapter.Any(v => HasMarkers(v.Text))) return chapter;

        var clean = chapter.Where(v => !HasMarkers(v.Text)).ToDictionary(v => v.Verse, v => v.Text);
        var repaired = new SortedDictionary<int, string>(clean);

        foreach (var glued in chapter.Where(v => HasMarkers(v.Text)).GroupBy(v => v.Text))
        {
            var markers = MarkerRegex().Matches(glued.Key);
            var lead = Clean(glued.Key[..markers[0].Index]);
            foreach (var row in glued)
                repaired[row.Verse] = lead.Length > 0 ? lead : Clean(BlockAfter(glued.Key, markers, 0));

            for (var i = 0; i < markers.Count; i++)
            {
                var block = Clean(BlockAfter(glued.Key, markers, i));
                if (block.Length == 0) continue;
                var (start, end) = Span(markers[i]);
                for (var verse = start; verse <= end; verse++)
                    if (!clean.ContainsKey(verse) && !glued.Any(r => r.Verse == verse))
                        repaired.TryAdd(verse, block);
            }
        }

        return repaired.Select(kv => new VerseText(kv.Key, kv.Value)).ToList();
    }

    private static string BlockAfter(string text, MatchCollection markers, int index)
    {
        var from = markers[index].Index + markers[index].Length;
        var to = index + 1 < markers.Count ? markers[index + 1].Index : text.Length;
        return text[from..to];
    }

    private static string Clean(string raw) => WhitespaceRegex().Replace(raw, " ").Trim();
}
