using System.Net;
using System.Text;
using ChurchProjection.Infrastructure.Bible;
using ChurchProjection.Infrastructure.Data;
using Microsoft.Data.Sqlite;
using Xunit;

namespace ChurchProjection.Parsing.Tests;

public class WordStudyImporterTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"cp-import-{Guid.NewGuid():N}.db");
    private readonly DatabaseService _db;
    private readonly WordStudyRepository _repo;

    public WordStudyImporterTests()
    {
        _db = new DatabaseService(_dbPath);
        _db.InitializeAsync().GetAwaiter().GetResult();
        _repo = new WordStudyRepository(_db);
    }

    private sealed class FakeStep(Func<string, string?> fileFor, byte[]? kjvZip = null) : HttpMessageHandler
    {
        public int Requests;
        public int KjvRequests;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Interlocked.Increment(ref Requests);
            if (request.RequestUri!.AbsolutePath.EndsWith(".zip", StringComparison.Ordinal))
            {
                Interlocked.Increment(ref KjvRequests);
                return Task.FromResult(kjvZip is null
                    ? new HttpResponseMessage(HttpStatusCode.NotFound)
                    : new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(kjvZip) });
            }
            var body = fileFor(Uri.UnescapeDataString(request.RequestUri!.AbsolutePath));
            return Task.FromResult(body is null
                ? new HttpResponseMessage(HttpStatusCode.NotFound)
                : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8) });
        }
    }

    private static string? StepFiles(string path) => path switch
    {
        _ when path.Contains("TAHOT Isa-Mal") =>
            "TAHOT header\nIsa.62.6#05=L\tשֹֽׁמְרִ֔ים\tsho.me.Rim\twatchmen\t{H8104H}\tHVqrmpa\n",
        _ when path.Contains("TAGNT Mat-Jhn") =>
            "Jhn.3.16#03=NKO\tἠγάπησεν (ēgapēsen)\tloved\tG0025=V-AAI-3S\tἀγαπάω=to love\tNA28\n",
        _ when path.Contains("TBESH") =>
            "H8104\tH8104H = a Meaning of\tH8104G\tשָׁמַר\tsha.mar\tH:V\tto keep: guard\t: guard\n",
        _ when path.Contains("TBESG") =>
            "G0025\tG0025 =\tG0025\tἀγαπάω\tagapaō\tG:V\tto love\t <b>ἀγαπάω</b>\n",
        _ => "",
    };

    private static byte[] KjvZip()
    {
        using var memory = new MemoryStream();
        using (var zip = new System.IO.Compression.ZipArchive(memory, System.IO.Compression.ZipArchiveMode.Create, leaveOpen: true))
        {
            using (var writer = new StreamWriter(zip.CreateEntry("24-ISAeng-kjv2006.usfm").Open()))
                writer.Write("\\id ISA\n\\c 62\n\\v 6 I have \\w set|strong=\"H6485\"\\w* \\w watchmen|strong=\"H8104\"\\w* upon thy walls\n");
            using (var copyright = new StreamWriter(zip.CreateEntry("copr.htm").Open()))
                copyright.Write("<p>Public Domain</p>");
        }
        return memory.ToArray();
    }

    [Fact]
    public async Task When_the_KJV_is_loaded_then_the_watchmen_word_carries_the_KJV_wording()
    {
        var importer = new WordStudyImporter(_repo, new HttpClient(new FakeStep(StepFiles, KjvZip())));

        await importer.EnsureImportedAsync();

        Assert.Equal("watchmen", Assert.Single(await _repo.GetVerseWordsAsync("Isaiah", 62, 6)).Kjv);
    }

    [Fact]
    public async Task When_the_KJV_cannot_be_reached_then_the_words_still_load_and_the_KJV_is_tried_again_later()
    {
        var step = new FakeStep(StepFiles);
        var importer = new WordStudyImporter(_repo, new HttpClient(step));

        await importer.EnsureImportedAsync();
        await importer.EnsureImportedAsync();

        Assert.Null(Assert.Single(await _repo.GetVerseWordsAsync("Isaiah", 62, 6)).Kjv);
        Assert.Equal(2, step.KjvRequests);
    }

    [Fact]
    public async Task When_the_words_are_first_needed_then_both_testaments_and_both_dictionaries_are_loaded()
    {
        var importer = new WordStudyImporter(_repo, new HttpClient(new FakeStep(StepFiles)));

        await importer.EnsureImportedAsync();

        Assert.Equal("to keep: guard", Assert.Single(await _repo.GetVerseWordsAsync("Isaiah", 62, 6)).Entry?.Gloss);
        Assert.Equal("to love", Assert.Single(await _repo.GetVerseWordsAsync("John", 3, 16)).Entry?.Gloss);
    }

    [Fact]
    public async Task When_the_words_are_already_loaded_then_nothing_is_downloaded_again()
    {
        var step = new FakeStep(StepFiles, KjvZip());
        var importer = new WordStudyImporter(_repo, new HttpClient(step));
        await importer.EnsureImportedAsync();
        var first = step.Requests;

        await importer.EnsureImportedAsync();

        Assert.Equal(first, step.Requests);
    }

    [Fact]
    public async Task When_STEP_Bible_cannot_be_reached_then_nothing_half_loaded_is_kept_and_it_can_try_again()
    {
        var importer = new WordStudyImporter(_repo, new HttpClient(new FakeStep(p => p.Contains("TBESG") ? null : StepFiles(p))));

        await Assert.ThrowsAsync<HttpRequestException>(() => importer.EnsureImportedAsync());

        Assert.False(await _repo.IsReadyAsync());
    }

    public void Dispose()
    {
        _db.Dispose();
        SqliteConnection.ClearAllPools();
        foreach (var path in new[] { _dbPath, _dbPath + "-wal", _dbPath + "-shm" })
            if (File.Exists(path)) File.Delete(path);
    }
}
