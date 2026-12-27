namespace ChurchProjection.Core.WordStudy;

/// <summary>The Hebrew or Greek words of one verse, loading the word data first if it isn't there yet.</summary>
public interface IWordStudySource
{
    Task<IReadOnlyList<VerseWord>> WordsForVerseAsync(string book, int chapter, int verse, CancellationToken ct = default);
}
