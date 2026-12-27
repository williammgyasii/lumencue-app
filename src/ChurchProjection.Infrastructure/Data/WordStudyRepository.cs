using System.Text.RegularExpressions;
using ChurchProjection.Core.WordStudy;
using Dapper;

namespace ChurchProjection.Infrastructure.Data;

/// <summary>Hebrew and Greek words of each verse, and their dictionary entries, in the local database.</summary>
public partial class WordStudyRepository
{
    private readonly DatabaseService _db;

    public WordStudyRepository(DatabaseService db) => _db = db;

    public async Task<bool> IsReadyAsync()
    {
        await using var conn = _db.GetConnection();
        return await conn.ExecuteScalarAsync<int>(
            """
            SELECT EXISTS (SELECT 1 FROM original_words LIMIT 1)
               AND EXISTS (SELECT 1 FROM lexicon WHERE meaning IS NOT NULL LIMIT 1)
            """).ConfigureAwait(false) == 1;
    }

    public async Task ImportAsync(IEnumerable<OriginalWord> words, IEnumerable<LexiconEntry> entries)
    {
        await _db.WriteLock.WaitAsync().ConfigureAwait(false);
        try
        {
            await using var conn = _db.GetConnection();
            await using var tx = await conn.BeginTransactionAsync().ConfigureAwait(false);
            await conn.ExecuteAsync(
                """
                INSERT OR REPLACE INTO original_words (book, chapter, verse, position, original, transliteration, english, strong)
                VALUES (@Book, @Chapter, @Verse, @Position, @Original, @Transliteration, @English, @Strong)
                """, words, tx).ConfigureAwait(false);
            await conn.ExecuteAsync(
                """
                INSERT OR REPLACE INTO lexicon (strong, lemma, transliteration, gloss, meaning)
                VALUES (@Strong, @Lemma, @Transliteration, @Gloss, @Meaning)
                """,
                entries, tx).ConfigureAwait(false);
            await tx.CommitAsync().ConfigureAwait(false);
        }
        finally
        {
            _db.WriteLock.Release();
        }
    }

    public async Task<bool> IsKjvReadyAsync()
    {
        await using var conn = _db.GetConnection();
        return await conn.ExecuteScalarAsync<int>("SELECT EXISTS (SELECT 1 FROM kjv_words LIMIT 1)").ConfigureAwait(false) == 1;
    }

    public async Task ImportKjvAsync(IEnumerable<KjvPhrase> phrases)
    {
        await _db.WriteLock.WaitAsync().ConfigureAwait(false);
        try
        {
            await using var conn = _db.GetConnection();
            await using var tx = await conn.BeginTransactionAsync().ConfigureAwait(false);
            await conn.ExecuteAsync(
                """
                INSERT OR REPLACE INTO kjv_words (book, chapter, verse, strong, occurrence, phrase)
                VALUES (@Book, @Chapter, @Verse, @Strong, @Occurrence, @Phrase)
                """, phrases, tx).ConfigureAwait(false);
            await tx.CommitAsync().ConfigureAwait(false);
        }
        finally
        {
            _db.WriteLock.Release();
        }
    }

    public async Task<IReadOnlyList<VerseWord>> GetVerseWordsAsync(string book, int chapter, int verse)
    {
        await using var conn = _db.GetConnection();
        var words = (await conn.QueryAsync<WordRow>(
            """
            SELECT book, chapter, verse, position, original, transliteration, english, strong
            FROM original_words WHERE book = @book AND chapter = @chapter AND verse = @verse
            ORDER BY position
            """, new { book, chapter, verse }).ConfigureAwait(false)).ToList();
        if (words.Count == 0) return [];

        var keys = words.SelectMany(w => new[] { w.Strong, PlainNumber(w.Strong) }).Distinct().ToArray();
        var entries = (await conn.QueryAsync<LexiconRow>(
                "SELECT strong, lemma, transliteration, gloss, meaning FROM lexicon WHERE strong IN @keys", new { keys })
            .ConfigureAwait(false))
            .ToDictionary(e => e.Strong, e => new LexiconEntry(e.Strong, e.Lemma, e.Transliteration, e.Gloss, e.Meaning ?? ""));

        var kjv = (await conn.QueryAsync<KjvRow>(
                "SELECT book, chapter, verse, occurrence, strong, phrase FROM kjv_words WHERE book = @book AND chapter = @chapter AND verse = @verse",
                new { book, chapter, verse }).ConfigureAwait(false))
            .Select(k => new KjvPhrase(k.Book, (int)k.Chapter, (int)k.Verse, (int)k.Occurrence, k.Strong, k.Phrase));

        var originals = words.Select(w =>
            new OriginalWord(w.Book, (int)w.Chapter, (int)w.Verse, (int)w.Position, w.Original, w.Transliteration, w.English, w.Strong)).ToList();
        var wording = KjvWording.Match(originals, kjv);

        return originals.Select(w => new VerseWord(w,
                entries.GetValueOrDefault(w.Strong) ?? entries.GetValueOrDefault(PlainNumber(w.Strong)),
                wording.GetValueOrDefault(w)))
            .ToList();
    }

    private sealed record KjvRow(string Book, long Chapter, long Verse, long Occurrence, string Strong, string Phrase);

    // "H3117G" is one meaning of H3117; the brief dictionary may only list the plain number.
    private static string PlainNumber(string strong) => TrailingLetter().Replace(strong, "");

    [GeneratedRegex("[A-Za-z]$")]
    private static partial Regex TrailingLetter();

    private sealed record WordRow(string Book, long Chapter, long Verse, long Position, string Original, string Transliteration, string English, string Strong);

    private sealed record LexiconRow(string Strong, string Lemma, string Transliteration, string Gloss, string? Meaning);
}
