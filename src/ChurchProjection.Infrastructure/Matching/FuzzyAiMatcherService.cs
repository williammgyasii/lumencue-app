using System.Reactive.Subjects;
using ChurchProjection.Core.Models.Content;
using ChurchProjection.Core.Parsing;
using ChurchProjection.Core.Services;
using Serilog;

namespace ChurchProjection.Infrastructure.Matching;

public class FuzzyAiMatcherService : IAiMatcherService
{
    private const int MaxResults = 5;
    // Upper bound on how many individual verse cards a single spoken range may produce, so an
    // accidental "verse one to one hundred" can't flood the suggestions list.
    private const int MaxRangeVerses = 30;
    private const int BodyPreviewLength = 200;

    private readonly IContentLibraryService _contentLibrary;

    // Immutable snapshots swapped on update so reads never take a lock.
    private volatile ContentSnapshot _content = new(PhraseMatchIndex.Build([]), new Dictionary<string, string>());
    // Verse ids are "Book|Chapter|Verse"; empty until IndexVerseQuotesAsync finishes.
    private volatile PhraseMatchIndex _verseQuotes = PhraseMatchIndex.Build([]);

    private sealed record ContentSnapshot(PhraseMatchIndex Index, IReadOnlyDictionary<string, string> TextById);

    // Selected translation; written from the UI thread, read on the matcher worker. Reference
    // assignment is atomic and volatile guarantees the worker sees the latest value.
    private volatile string _currentTranslation = "BSB";

    // Anchor for spoken verse navigation ("next verse"); updated only from the once-per-utterance
    // segment stream so it is never reset by stale sliding-window text. Always a single verse.
    private volatile ScriptureReference? _navAnchor;
    private volatile ScriptureReference? _liveScripture;

    // Stitches a reference spoken in fragments across pauses (book → chapter → verse). The gap timeout
    // comfortably bridges a preacher's mid-reference pauses without gluing on unrelated later numbers.
    private readonly SpokenReferenceBuilder _referenceBuilder = new(TimeSpan.FromSeconds(30));

    // Written from the UI thread on mode switches; read on the matcher worker. Volatile is enough.
    private volatile bool _includeContentMatches = true;

    // Surfaces references that parsed but don't exist anywhere in the Bible (book + chapter recognised
    // but no verses, not even the chapter). The UI turns these into a transient "doesn't exist" toast.
    private readonly Subject<ReferenceNotFound> _referenceNotFound = new();
    public IObservable<ReferenceNotFound> ReferenceNotFound => _referenceNotFound;

    // De-dupe the not-found signal: the same missing reference recurs across overlapping interim and
    // final transcript windows, so without this a single mis-spoken "John 99" would toast repeatedly.
    private static readonly TimeSpan NotFoundDedupeWindow = TimeSpan.FromSeconds(15);
    private readonly object _notFoundLock = new();
    private string? _lastNotFoundLabel;
    private DateTimeOffset _lastNotFoundAt;

    public string CurrentTranslation
    {
        get => _currentTranslation;
        set => _currentTranslation = string.IsNullOrWhiteSpace(value) ? "BSB" : value;
    }

    public bool IncludeContentMatches
    {
        get => _includeContentMatches;
        set => _includeContentMatches = value;
    }

    public FuzzyAiMatcherService(IContentLibraryService contentLibrary)
    {
        _contentLibrary = contentLibrary;
    }

    public void UpdateContentLibrary(IEnumerable<string> contentTexts, IEnumerable<string> contentIds)
    {
        var texts = contentTexts.ToList();
        var ids = contentIds.ToList();
        var count = Math.Min(texts.Count, ids.Count);

        var textById = new Dictionary<string, string>(count);
        for (int i = 0; i < count; i++)
            textById[ids[i]] = texts[i];

        _content = new ContentSnapshot(PhraseMatchIndex.Build(textById.Select(p => (p.Key, p.Value))), textById);
        Log.Debug("AI matcher index updated with {Count} items", textById.Count);
    }

    public async Task IndexVerseQuotesAsync(IReadOnlyList<string> translations, CancellationToken cancellationToken = default)
    {
        var started = DateTime.UtcNow;
        var verses = new List<(string Id, string Text)>();
        foreach (var translation in translations)
        {
            cancellationToken.ThrowIfCancellationRequested();
            foreach (var v in await _contentLibrary.GetAllVersesAsync(translation, cancellationToken).ConfigureAwait(false))
                verses.Add(($"{v.Book}|{v.Chapter}|{v.VerseStart}", v.Text));
        }

        _verseQuotes = await Task.Run(() => PhraseMatchIndex.Build(verses), cancellationToken).ConfigureAwait(false);
        Log.Information("Verse quote matching ready: {Count} verses from {Translations} in {Ms} ms",
            verses.Count, string.Join(",", translations), (int)(DateTime.UtcNow - started).TotalMilliseconds);
    }

    public async Task<List<AiSuggestion>> MatchAsync(string transcriptChunk, bool scriptureOnly = false, CancellationToken cancellationToken = default)
    {
        var suggestions = new List<AiSuggestion>();

        var refs = ScriptureReferenceParser.ExtractFromSpoken(transcriptChunk);
        if (refs.Count == 0)
            refs = ScriptureReferenceParser.ExtractAll(transcriptChunk);

        foreach (var r in refs)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await AddScriptureSuggestionsAsync(r, suggestions, cancellationToken).ConfigureAwait(false);
        }

        await AddVerseQuoteSuggestionsAsync(transcriptChunk, suggestions, cancellationToken).ConfigureAwait(false);

        if (scriptureOnly || !_includeContentMatches || suggestions.Count >= MaxResults) return suggestions;

        AddFuzzySuggestions(transcriptChunk, suggestions, cancellationToken);
        return suggestions;
    }

    public void NoteSpokenSegment(string finalSegmentText)
    {
        if (string.IsNullOrWhiteSpace(finalSegmentText)) return;

        var refs = ScriptureReferenceParser.ExtractFromSpoken(finalSegmentText);
        if (refs.Count == 0) return;

        // The most recently spoken reference becomes the navigation anchor. A whole-chapter
        // mention ("Matthew 5") anchors to verse 1 so "next verse" lands on verse 2.
        var last = refs[^1];
        _navAnchor = new ScriptureReference(last.Book, last.Chapter, last.VerseStart, VerseEnd: null);
    }

    public async Task<List<AiSuggestion>> AccumulateSpokenAsync(string finalSegmentText, CancellationToken cancellationToken = default)
    {
        var heard = _referenceBuilder.Accept(finalSegmentText, DateTimeOffset.UtcNow);
        if (heard is null) return [];
        var bookOnly = _referenceBuilder.LastWasBookOnly;
        var reference = ReadingAlong.Resolve(heard, _referenceBuilder.LastVerseWasLoose, _liveScripture);

        // Keep the spoken-navigation anchor aligned with what was just (progressively) referenced.
        _navAnchor = new ScriptureReference(reference.Book, reference.Chapter, reference.VerseStart, VerseEnd: null);

        var suggestions = new List<AiSuggestion>();
        await AddScriptureSuggestionsAsync(reference, suggestions, cancellationToken).ConfigureAwait(false);
        return bookOnly
            ? suggestions.Select(s => s with { MatchType = "scripture_book" }).ToList()
            : suggestions;
    }

    public void NoteLiveScripture(ScriptureReference? live) => _liveScripture = live;

    public async Task<List<AiSuggestion>> NavigateAsync(NavCommand command, CancellationToken cancellationToken = default)
    {
        var anchor = _navAnchor;
        if (anchor is null || command == NavCommand.None) return [];

        var targetVerse = command == NavCommand.NextVerse ? anchor.VerseStart + 1 : anchor.VerseStart - 1;
        if (targetVerse < 1) return [];

        var target = new ScriptureReference(anchor.Book, anchor.Chapter, targetVerse, VerseEnd: null);

        var verses = await _contentLibrary
            .GetOrFetchVersesAsync(target, CurrentTranslation, localOnly: false, cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        if (verses.Count == 0) return [];

        // Step the anchor forward so a string of "next verse" commands keeps advancing.
        _navAnchor = target;

        var v = verses[0];
        return
        [
            new AiSuggestion(
                ContentId: $"scripture:{v.Book}:{v.Chapter}:{v.VerseStart}",
                Title: v.Reference,
                Body: v.Text,
                Footer: $"{v.Reference} ({v.Translation})",
                Score: 1.0,
                MatchType: "scripture_reference"),
        ];
    }

    private async Task AddScriptureSuggestionsAsync(ScriptureReference r, List<AiSuggestion> suggestions, CancellationToken cancellationToken)
    {
        var isWholeChapter = r.VerseStart == 1 && r.VerseEnd is >= ScriptureReference.WholeChapterSentinel;

        // Resolve against the operator's selected translation. Downloaded translations are an
        // instant local (memory/SQLite) hit; anything not yet cached hydrates the whole chapter in
        // a single call. This runs on the engine's background worker and is cancelled the moment a
        // fresher transcript window arrives, so a slow fetch never stalls the live UI.
        var verses = await _contentLibrary
            .GetOrFetchVersesAsync(r, CurrentTranslation, localOnly: false, cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        if (verses.Count == 0)
        {
            // A specific verse that doesn't exist in the chapter — a mis-spoken or mis-heard number
            // such as "Isaiah 4:8" when Isaiah 4 has only 6 verses — would otherwise surface nothing,
            // leaving the operator thinking the reference was missed entirely. If the chapter itself
            // exists, fall back to it (labelled as the chapter, never a wrong specific verse) so the
            // recognised book + chapter stays actionable.
            var chapterExists = false;
            if (!isWholeChapter && r.VerseStart > 0)
                chapterExists = await AddOutOfRangeChapterFallbackAsync(r, suggestions, cancellationToken).ConfigureAwait(false);

            // Nothing at all resolved — not the verse, not the chapter. The reference simply isn't in
            // the Bible (e.g. "John 99"), so tell the operator rather than going silent.
            if (!chapterExists)
                EmitReferenceNotFound(r);
            return;
        }

        if (isWholeChapter)
        {
            // A chapter-only mention ("Matthew 5") almost always means verse 1. Surface just that;
            // the operator can pull the rest into the library via "Show Full Chapter" if needed.
            var first = verses[0];
            suggestions.Add(new AiSuggestion(
                ContentId: $"scripture:{first.Book}:{first.Chapter}:{first.VerseStart}",
                Title: first.Reference,
                Body: first.Text,
                Footer: $"{first.Reference} ({first.Translation})",
                Score: 1.0,
                MatchType: "scripture_reference"));
            return;
        }

        // An explicitly spoken verse range ("John 1 verse one to five") is surfaced as one card per
        // verse — John 1:1, John 1:2, … John 1:5 — because the preacher reads them one at a time, so
        // the operator wants to project each individually rather than the whole block at once. The
        // span is shown in full (not capped at MaxResults, which is for fuzzy lyric matches).
        var isExplicitRange = r.VerseEnd.HasValue && r.VerseEnd.Value > r.VerseStart;
        var take = isExplicitRange ? MaxRangeVerses : MaxResults;
        var ordered = isExplicitRange ? verses.OrderBy(v => v.VerseStart).ToList() : verses;

        foreach (var v in ordered.Take(take))
        {
            suggestions.Add(new AiSuggestion(
                ContentId: $"scripture:{v.Book}:{v.Chapter}:{v.VerseStart}",
                Title: v.Reference,
                Body: v.Text,
                Footer: $"{v.Reference} ({v.Translation})",
                Score: 1.0,
                MatchType: "scripture_reference"));
        }
    }

    // Surfaces the chapter when a spoken verse was out of range. The chapter was just hydrated into the
    // cache by the failed verse lookup, so this is an instant local hit (no extra network round-trip).
    // Returns true when the chapter exists (a fallback suggestion was added), false when it does not —
    // letting the caller distinguish "verse out of range" from "reference doesn't exist at all".
    private async Task<bool> AddOutOfRangeChapterFallbackAsync(ScriptureReference r, List<AiSuggestion> suggestions, CancellationToken cancellationToken)
    {
        var chapterRef = new ScriptureReference(r.Book, r.Chapter, VerseStart: 1, VerseEnd: ScriptureReference.WholeChapterSentinel);
        var chapterVerses = await _contentLibrary
            .GetOrFetchVersesAsync(chapterRef, CurrentTranslation, localOnly: false, cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        if (chapterVerses.Count == 0) return false;

        var first = chapterVerses[0];
        suggestions.Add(new AiSuggestion(
            ContentId: $"scripture:{first.Book}:{first.Chapter}:{first.VerseStart}",
            Title: $"{first.Book} {first.Chapter}",
            Body: first.Text,
            Footer: $"{first.Book} {first.Chapter} ({first.Translation}) — verse {r.VerseStart} not found",
            Score: 0.9,
            MatchType: "scripture_reference"));
        return true;
    }

    // Announces a reference that resolved to nothing, suppressing repeats of the same reference within
    // a short window. The compare-and-set must be atomic, so just this tiny section takes a lock; the
    // surrounding match path stays lock-free.
    private void EmitReferenceNotFound(ScriptureReference r)
    {
        var label = r.VerseEnd is >= ScriptureReference.WholeChapterSentinel
            ? $"{r.Book} {r.Chapter}"
            : r.ToShortString();

        var now = DateTimeOffset.UtcNow;
        lock (_notFoundLock)
        {
            if (_lastNotFoundLabel == label && now - _lastNotFoundAt < NotFoundDedupeWindow)
                return;
            _lastNotFoundLabel = label;
            _lastNotFoundAt = now;
        }

        Log.Information("Spoken reference {Reference} does not exist in the Bible", label);
        _referenceNotFound.OnNext(new ReferenceNotFound(label));
    }

    private async Task AddVerseQuoteSuggestionsAsync(string transcriptChunk, List<AiSuggestion> suggestions, CancellationToken cancellationToken)
    {
        foreach (var match in _verseQuotes.Match(transcriptChunk))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var parts = match.Id.Split('|');
            var reference = new ScriptureReference(parts[0], int.Parse(parts[1]), int.Parse(parts[2]), VerseEnd: null);
            var contentId = $"scripture:{reference.Book}:{reference.Chapter}:{reference.VerseStart}";
            if (suggestions.Any(s => s.ContentId == contentId)) continue;

            var verses = await _contentLibrary
                .GetOrFetchVersesAsync(reference, CurrentTranslation, localOnly: true, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            if (verses.Count == 0) continue;

            var v = verses[0];
            suggestions.Add(new AiSuggestion(
                ContentId: contentId,
                Title: v.Reference,
                Body: v.Text,
                Footer: $"{v.Reference} ({v.Translation})",
                Score: match.Score,
                MatchType: "scripture_quote"));
        }
    }

    private void AddFuzzySuggestions(string transcriptChunk, List<AiSuggestion> suggestions, CancellationToken cancellationToken)
    {
        var content = _content;
        cancellationToken.ThrowIfCancellationRequested();

        foreach (var match in content.Index.Match(transcriptChunk))
        {
            if (suggestions.Any(s => s.ContentId == match.Id)) continue;

            var text = content.TextById[match.Id];
            var lines = text.Split('\n', StringSplitOptions.RemoveEmptyEntries);
            var title = lines.Length > 0 ? lines[0] : match.Id;
            var body = text.Length > BodyPreviewLength ? text[..BodyPreviewLength] + "..." : text;

            suggestions.Add(new AiSuggestion(
                ContentId: match.Id,
                Title: title,
                Body: body,
                Footer: "",
                Score: match.Score,
                MatchType: "fuzzy"));
        }
    }
}
