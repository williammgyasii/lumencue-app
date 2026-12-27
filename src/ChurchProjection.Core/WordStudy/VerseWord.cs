namespace ChurchProjection.Core.WordStudy;

/// <summary>A word of the verse, its dictionary entry, and the KJV's wording for it ("ye that make mention").</summary>
public sealed record VerseWord(OriginalWord Word, LexiconEntry? Entry, string? Kjv = null);
