using ChurchProjection.Core.WordStudy;
using ReactiveUI;

namespace ChurchProjection.UI.ViewModels.Operator;

/// <summary>One word in the Words panel, worded for the live translation: the KJV's own words when KJV is live,
/// with STEP's word-for-word English beside them as <see cref="Literal"/>.</summary>
public sealed class WordChoice(VerseWord verse, bool kjvLive) : ReactiveObject
{
    private bool _isLive;
    private bool _showMeanings;

    public VerseWord Verse { get; } = verse;
    public OriginalWord Word => Verse.Word;
    public string English { get; } = kjvLive && verse.Kjv is { } kjv ? kjv : verse.Word.English;
    public string Literal => English == Word.English ? "" : Word.English;
    public bool HasLiteral => Literal.Length > 0;
    public IReadOnlyList<MeaningChoice> Meanings { get; } = WordStrip.Meanings(verse).Select(m => new MeaningChoice(m)).ToList();

    public bool IsLive
    {
        get => _isLive;
        set => this.RaiseAndSetIfChanged(ref _isLive, value);
    }

    /// <summary>Marks the word live (or not) with the meaning on the strip; no meaning means the short one.</summary>
    public void SetLive(bool live, string? meaning = null)
    {
        IsLive = live;
        var shown = live ? meaning ?? Meanings.FirstOrDefault()?.Text : null;
        foreach (var m in Meanings) m.IsLive = shown is not null && m.Text == shown;
    }

    /// <summary>The card's list of meanings is open, for picking which one goes on the strip.</summary>
    public bool ShowMeanings
    {
        get => _showMeanings;
        set => this.RaiseAndSetIfChanged(ref _showMeanings, value);
    }
}
