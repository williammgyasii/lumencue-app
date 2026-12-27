using ChurchProjection.Core.WordStudy;
using ChurchProjection.Infrastructure.Data;
using Microsoft.Data.Sqlite;
using Xunit;

namespace ChurchProjection.Parsing.Tests;

public class WordStudyRepositoryTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"cp-words-{Guid.NewGuid():N}.db");
    private readonly DatabaseService _db;
    private readonly WordStudyRepository _repo;

    private static readonly OriginalWord Watchmen = new("Isaiah", 62, 6, 5, "שֹֽׁמְרִ֔ים", "shomerim", "watchmen", "H8104H");
    private static readonly OriginalWord Remembrancers = new("Isaiah", 62, 6, 13, "הַמַּזְכִּרִים֙", "hamazkirim", "O those [who] cause to remember", "H2142");
    private static readonly OriginalWord Day = new("Isaiah", 62, 6, 7, "הַיּ֧וֹם", "haiyom", "the day", "H3117G");

    private static readonly LexiconEntry Shamar = new("H8104H", "שָׁמַר", "shamar", "to keep: guard");
    private static readonly LexiconEntry Zakhar = new("H2142", "זָכַר", "zakhar", "to remember");
    private static readonly LexiconEntry Yom = new("H3117", "יוֹם", "yom", "day");

    public WordStudyRepositoryTests()
    {
        _db = new DatabaseService(_dbPath);
        _db.InitializeAsync().GetAwaiter().GetResult();
        _repo = new WordStudyRepository(_db);
    }

    [Fact]
    public async Task When_nothing_is_imported_yet_then_it_is_not_ready_and_a_verse_has_no_words()
    {
        Assert.False(await _repo.IsReadyAsync());
        Assert.Empty(await _repo.GetVerseWordsAsync("Isaiah", 62, 6));
    }

    [Fact]
    public async Task When_Isaiah_62_6_is_imported_then_its_words_come_back_in_reading_order_with_their_meaning()
    {
        await _repo.ImportAsync([Remembrancers, Watchmen], [Shamar, Zakhar]);

        var words = await _repo.GetVerseWordsAsync("Isaiah", 62, 6);

        Assert.True(await _repo.IsReadyAsync());
        Assert.Equal(["watchmen", "O those [who] cause to remember"], words.Select(w => w.Word.English));
        Assert.Equal("to keep: guard", words[0].Entry?.Gloss);
        Assert.Equal("zakhar", words[1].Entry?.Transliteration);
    }

    [Fact]
    public async Task When_a_word_has_a_finer_meaning_number_than_the_dictionary_then_the_plain_number_is_used()
    {
        await _repo.ImportAsync([Day], [Yom]);

        var word = Assert.Single(await _repo.GetVerseWordsAsync("isaiah", 62, 6));

        Assert.Equal("day", word.Entry?.Gloss);
    }

    [Fact]
    public async Task When_a_dictionary_entry_has_a_full_meaning_then_it_comes_back_with_the_word()
    {
        await _repo.ImportAsync([Remembrancers], [Zakhar with { Meaning = "1) to remember, recall\n1a) (Qal) to remember" }]);

        var word = Assert.Single(await _repo.GetVerseWordsAsync("Isaiah", 62, 6));

        Assert.Equal("1) to remember, recall\n1a) (Qal) to remember", word.Entry?.Meaning);
    }

    [Fact]
    public async Task When_the_words_were_imported_before_full_meanings_existed_then_it_is_not_ready()
    {
        await _repo.ImportAsync([Watchmen], [Shamar]);
        await using (var conn = _db.GetConnection())
            await Dapper.SqlMapper.ExecuteAsync(conn, "UPDATE lexicon SET meaning = NULL");

        Assert.False(await _repo.IsReadyAsync());
    }

    [Fact]
    public async Task When_the_import_runs_twice_then_no_word_is_doubled()
    {
        await _repo.ImportAsync([Watchmen], [Shamar]);
        await _repo.ImportAsync([Watchmen], [Shamar]);

        Assert.Single(await _repo.GetVerseWordsAsync("Isaiah", 62, 6));
    }

    public void Dispose()
    {
        _db.Dispose();
        SqliteConnection.ClearAllPools();
        foreach (var path in new[] { _dbPath, _dbPath + "-wal", _dbPath + "-shm" })
            if (File.Exists(path)) File.Delete(path);
    }
}
