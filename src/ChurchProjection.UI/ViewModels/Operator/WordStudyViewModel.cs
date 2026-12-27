using System.Collections.ObjectModel;
using ChurchProjection.Core.Models.Content;
using ChurchProjection.Core.WordStudy;
using ReactiveUI;
using Serilog;

namespace ChurchProjection.UI.ViewModels.Operator;

/// <summary>The Words panel: the Hebrew or Greek words of the verse that is live, for the operator to pick from.</summary>
public sealed class WordStudyViewModel : ReactiveObject
{
    private const string NoVerse = "Put a verse live to see its Hebrew or Greek words.";

    private readonly IWordStudySource _source;
    private ScriptureReference? _shown;
    private List<VerseWord> _verseWords = [];
    private string? _liveMeaning;
    private int _generation;
    private string _status = NoVerse;

    public WordStudyViewModel(IWordStudySource source)
    {
        _source = source;
        Words.CollectionChanged += (_, _) => this.RaisePropertyChanged(nameof(HasWords));
    }

    public ObservableCollection<WordChoice> Words { get; } = [];

    public void MarkLive(WordChoice? live, string? meaning = null)
    {
        foreach (var word in Words) word.SetLive(ReferenceEquals(word, live), meaning);
        _liveMeaning = meaning;
    }

    /// <summary>The strip for the live word, worded for the live translation with the meaning the operator picked.</summary>
    public WordStrip? LiveStrip => Words.FirstOrDefault(w => w.IsLive) is { } live
        ? WordStrip.For(live.Verse, IsKjvLive, _liveMeaning)
        : null;

    /// <summary>KJV is the one translation whose own wording is matched to each Hebrew and Greek word.</summary>
    public bool IsKjvLive { get; private set; }

    public bool HasWords => Words.Count > 0;

    public string Status
    {
        get => _status;
        private set => this.RaiseAndSetIfChanged(ref _status, value);
    }

    /// <summary>The live verse's reference, so a word card can go live under it.</summary>
    public string Reference => _shown is null ? "" : $"{_shown.Book} {_shown.Chapter}:{_shown.VerseStart}";

    /// <summary>Lists the live verse's words. Returns true when the same verse only changed translation,
    /// so a word already on the strip must be re-sent in the new wording.</summary>
    public async Task<bool> ShowVerseAsync(ScriptureReference? live, string? translation = null)
    {
        var kjvLive = string.Equals(translation, "KJV", StringComparison.OrdinalIgnoreCase);
        if (SameVerse(live, _shown) && (HasWords || Status != NoVerse))
        {
            if (kjvLive == IsKjvLive) return false;
            Reword(kjvLive);
            return true;
        }

        var generation = ++_generation;
        _shown = live;
        IsKjvLive = kjvLive;
        _verseWords = [];
        Words.Clear();
        if (live is null)
        {
            Status = NoVerse;
            return false;
        }

        Status = "Loading Hebrew and Greek words…";
        try
        {
            var words = await _source.WordsForVerseAsync(live.Book, live.Chapter, live.VerseStart).ConfigureAwait(true);
            if (generation != _generation) return false;
            _verseWords = words.Where(w => !w.Word.English.StartsWith('<')).ToList();
            foreach (var word in _verseWords) Words.Add(new WordChoice(word, IsKjvLive));
            Status = words.Count > 0 ? "" : "No Hebrew or Greek words for this verse.";
        }
        catch (Exception ex)
        {
            if (generation != _generation) return false;
            Log.Warning(ex, "Word study could not load {Book} {Chapter}:{Verse}", live.Book, live.Chapter, live.VerseStart);
            _shown = null;
            Status = "Couldn't load the Hebrew and Greek words. Check the internet, then put the verse live again.";
        }
        return false;
    }

    private void Reword(bool kjvLive)
    {
        IsKjvLive = kjvLive;
        var live = Words.FirstOrDefault(w => w.IsLive)?.Verse;
        Words.Clear();
        foreach (var word in _verseWords) Words.Add(new WordChoice(word, kjvLive));
        MarkLive(Words.FirstOrDefault(w => ReferenceEquals(w.Verse, live)), _liveMeaning);
    }

    private static bool SameVerse(ScriptureReference? a, ScriptureReference? b) =>
        a is not null && b is not null
        && string.Equals(a.Book, b.Book, StringComparison.OrdinalIgnoreCase)
        && a.Chapter == b.Chapter && a.VerseStart == b.VerseStart;
}
