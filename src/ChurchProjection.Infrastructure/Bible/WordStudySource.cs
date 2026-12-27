using ChurchProjection.Core.WordStudy;
using ChurchProjection.Infrastructure.Data;

namespace ChurchProjection.Infrastructure.Bible;

public sealed class WordStudySource : IWordStudySource
{
    private readonly WordStudyImporter _importer;
    private readonly WordStudyRepository _repo;

    public WordStudySource(WordStudyImporter importer, WordStudyRepository repo)
    {
        _importer = importer;
        _repo = repo;
    }

    public async Task<IReadOnlyList<VerseWord>> WordsForVerseAsync(string book, int chapter, int verse, CancellationToken ct = default)
    {
        await _importer.EnsureImportedAsync(ct).ConfigureAwait(false);
        return await _repo.GetVerseWordsAsync(book, chapter, verse).ConfigureAwait(false);
    }
}
