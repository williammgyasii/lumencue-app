namespace ChurchProjection.Core.WordStudy;

/// <summary>One Hebrew or Greek word of a verse, in reading order, with the English it stands for.</summary>
public sealed record OriginalWord(
    string Book,
    int Chapter,
    int Verse,
    int Position,
    string Original,
    string Transliteration,
    string English,
    string Strong);

/// <summary>A dictionary headword for a Strong's number, e.g. H8104 שָׁמַר shamar "to keep: guard".</summary>
public sealed record LexiconEntry(string Strong, string Lemma, string Transliteration, string Gloss, string Meaning = "");
