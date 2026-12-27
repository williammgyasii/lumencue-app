using System.Text.RegularExpressions;

namespace ChurchProjection.Core.Services;

public sealed record PhraseMatch(string Id, double Score);

/// <summary>
/// Finds which texts (verses, song lyrics) a stretch of heard speech is quoting, by the three-word
/// runs they share. A run is weighted by how rare it is across the texts, so "and the Lord said"
/// proves nothing and "lengthen thy cords" proves a lot. One misheard word only breaks the three
/// runs it sits in, so a quote survives transcription slips.
///
/// Several texts may share one id (the same verse in several translations); rarity is counted per
/// id, so a run every translation of Isaiah 54:2 shares still counts as rare.
/// </summary>
public sealed partial class PhraseMatchIndex
{
    private const int MaxResults = 5;
    // Rare runs that must line up, about six words only this text has. 2.5 from replaying a real
    // service: 1.5 let four-word chance overlaps through, 3.0 missed half-verse quotes.
    private const double MinMatchedWeight = 2.5;
    // Short famous verses ("The LORD is my shepherd; I shall not want") share every run with other
    // verses and never reach 2.5, so a text heard whole, or seven words of it heard in a row, needs
    // less. Replaying every saved service, these added seven real quotes and no chance overlaps.
    private const double MinWholeTextWeight = 1.5;
    private const double WholeTextShare = 0.9;
    private const int MinUnbrokenRuns = 5;
    private const double MinUnbrokenWeight = 2.0;
    // Share of the shorter side (what was heard, or the text) that must be covered.
    // 0.35 from replaying a real service: real readings scored 40–100%, chance overlaps 26–34%.
    private const double MinScore = 0.35;

    private readonly string[] _ids;
    private readonly int[] _idOf;
    private readonly double[] _textWeights;
    // Sorted by run key, then id; each run's postings are the texts (by index) that contain it.
    private readonly ulong[] _keys;
    private readonly int[] _texts;
    private readonly Dictionary<string, int> _vocabulary;

    private PhraseMatchIndex(string[] ids, int[] idOf, ulong[] keys, int[] texts, Dictionary<string, int> vocabulary)
    {
        _ids = ids;
        _idOf = idOf;
        _keys = keys;
        _texts = texts;
        _vocabulary = vocabulary;
        _textWeights = new double[ids.Length];

        for (var start = 0; start < _keys.Length;)
        {
            var end = RangeEnd(start);
            var weight = Weight(start, end);
            for (var i = start; i < end; i++)
                _textWeights[_texts[i]] += weight;
            start = end;
        }
    }

    public static PhraseMatchIndex Build(IEnumerable<(string Id, string Text)> texts)
    {
        var vocabulary = new Dictionary<string, int>(StringComparer.Ordinal);
        var idNumbers = new Dictionary<string, int>(StringComparer.Ordinal);
        var ids = new List<string>();
        var idOf = new List<int>();
        var postings = new List<(ulong Key, int Id, int Text)>();

        foreach (var (id, text) in texts)
        {
            var words = Words(text).Select(w => WordId(vocabulary, w)).ToArray();
            var textIndex = ids.Count;
            var idNumber = WordId(idNumbers, id);
            ids.Add(id);
            idOf.Add(idNumber);
            foreach (var key in Runs(words).Distinct())
                postings.Add((key, idNumber, textIndex));
        }

        postings.Sort();
        return new PhraseMatchIndex(
            [.. ids],
            [.. idOf],
            postings.Select(p => p.Key).ToArray(),
            postings.Select(p => p.Text).ToArray(),
            vocabulary);
    }

    public IReadOnlyList<PhraseMatch> Match(string heard)
    {
        var words = Words(heard).Select(w => _vocabulary.GetValueOrDefault(w, -1)).ToArray();
        var heardRuns = new List<ulong?>();
        for (var i = 0; i + 2 < words.Length; i++)
            heardRuns.Add(words[i] < 0 || words[i + 1] < 0 || words[i + 2] < 0
                ? null
                : Key(words[i], words[i + 1], words[i + 2]));
        if (heardRuns.Count == 0) return [];

        var matched = new Dictionary<int, double>();
        var firstRun = new Dictionary<int, int>();
        var lastRun = new Dictionary<int, int>();
        var adjacentRun = new HashSet<int>();
        var unbrokenRuns = new Dictionary<int, int>();
        var longestUnbroken = new Dictionary<int, int>();
        var previousHits = new HashSet<int>();
        // heardWeightBefore[i] = weight of all heard runs before run i.
        var heardWeightBefore = new double[heardRuns.Count + 1];
        var seen = new HashSet<ulong>();

        for (var position = 0; position < heardRuns.Count; position++)
        {
            var run = heardRuns[position];
            var hits = new HashSet<int>();
            var runWeight = 0.0;
            if (run is not { } key || !TryFind(key, out var start, out var end))
            {
                // A run that appears in no text is as rare as it gets.
                runWeight = 1.0;
            }
            else if (seen.Add(key))
            {
                runWeight = Weight(start, end);
                for (var i = start; i < end; i++)
                {
                    var text = _texts[i];
                    matched[text] = matched.GetValueOrDefault(text) + runWeight;
                    firstRun.TryAdd(text, position);
                    lastRun[text] = position;
                    hits.Add(text);
                    if (previousHits.Contains(text)) adjacentRun.Add(text);
                    unbrokenRuns[text] = previousHits.Contains(text) ? unbrokenRuns[text] + 1 : 1;
                    longestUnbroken[text] = Math.Max(longestUnbroken.GetValueOrDefault(text), unbrokenRuns[text]);
                }
            }
            heardWeightBefore[position + 1] = heardWeightBefore[position] + runWeight;
            previousHits = hits;
        }

        // A quote is scored against the stretch of speech it was heard in, not everything said around
        // it, so half a verse quoted mid-sermon still counts.
        double QuotedWeight(int text) => heardWeightBefore[lastRun[text] + 1] - heardWeightBefore[firstRun[text]];

        bool LinesUp(int text, double weight) =>
            weight >= MinMatchedWeight
            || (weight >= MinWholeTextWeight && weight >= WholeTextShare * _textWeights[text])
            || (weight >= MinUnbrokenWeight && longestUnbroken[text] >= MinUnbrokenRuns);

        return matched
            .Where(m => adjacentRun.Contains(m.Key) && LinesUp(m.Key, m.Value))
            .Select(m => (Id: _ids[m.Key], Matched: m.Value,
                Score: Math.Min(1.0, m.Value / Math.Min(QuotedWeight(m.Key), _textWeights[m.Key]))))
            .Where(m => m.Score >= MinScore)
            .GroupBy(m => m.Id)
            .Select(g => g.MaxBy(m => (m.Score, m.Matched)))
            .OrderByDescending(m => m.Score)
            .ThenByDescending(m => m.Matched)
            .Take(MaxResults)
            .Select(m => new PhraseMatch(m.Id, m.Score))
            .ToList();
    }

    // 1 for a run only one id has, falling off as more ids share it. Postings are sorted by id within
    // a run, so distinct ids are counted in one pass.
    private double Weight(int start, int end)
    {
        var distinctIds = 1;
        for (var i = start + 1; i < end; i++)
            if (_idOf[_texts[i]] != _idOf[_texts[i - 1]]) distinctIds++;
        return 1.0 / distinctIds;
    }

    private int RangeEnd(int start)
    {
        var end = start + 1;
        while (end < _keys.Length && _keys[end] == _keys[start]) end++;
        return end;
    }

    private bool TryFind(ulong key, out int start, out int end)
    {
        start = Array.BinarySearch(_keys, key);
        end = start;
        if (start < 0) return false;
        while (start > 0 && _keys[start - 1] == key) start--;
        end = RangeEnd(start);
        return true;
    }

    private static IEnumerable<ulong> Runs(int[] words)
    {
        for (var i = 0; i + 2 < words.Length; i++)
            yield return Key(words[i], words[i + 1], words[i + 2]);
    }

    private static ulong Key(int a, int b, int c) => ((ulong)(uint)a << 42) | ((ulong)(uint)b << 21) | (uint)c;

    private static int WordId(Dictionary<string, int> vocabulary, string word)
    {
        if (!vocabulary.TryGetValue(word, out var id))
        {
            id = vocabulary.Count;
            vocabulary[word] = id;
        }
        return id;
    }

    private static IEnumerable<string> Words(string text) =>
        WordPattern().Matches(text.ToLowerInvariant().Replace("\u2019", "").Replace("'", ""))
            .Select(m => Archaic.GetValueOrDefault(m.Value, m.Value));

    // King James wording the transcriber writes in modern form, folded the same way on both sides.
    private static readonly Dictionary<string, string> Archaic = new(StringComparer.Ordinal)
    {
        ["thine"] = "thy",
        ["hath"] = "has",
        ["had"] = "has",
    };

    [GeneratedRegex("[a-z0-9]+")]
    private static partial Regex WordPattern();
}
