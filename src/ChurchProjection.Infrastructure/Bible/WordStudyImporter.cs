using System.IO.Compression;
using System.Text.RegularExpressions;
using ChurchProjection.Core.Bible;
using ChurchProjection.Core.WordStudy;
using ChurchProjection.Infrastructure.Data;
using Serilog;

namespace ChurchProjection.Infrastructure.Bible;

/// <summary>
/// Loads the Hebrew/Greek word lists and brief dictionaries from STEPBible's own repository the first
/// time word study is opened. STEP asks that the data be fetched from them rather than passed around,
/// so nothing is bundled. Data © STEP Bible (www.STEPBible.org), CC BY 4.0.
/// </summary>
public sealed partial class WordStudyImporter
{
    private const string Repository = "https://raw.githubusercontent.com/STEPBible/STEPBible-Data/master/";

    /// <summary>The KJV with each word tagged by its Strong's number; public domain (eBible.org).</summary>
    private const string KjvZip = "https://ebible.org/Scriptures/eng-kjv2006_usfm.zip";

    private static readonly string[] WordFiles =
    [
        "Translators Amalgamated OT+NT/TAHOT Gen-Deu - Translators Amalgamated Hebrew OT - STEPBible.org CC BY.txt",
        "Translators Amalgamated OT+NT/TAHOT Jos-Est - Translators Amalgamated Hebrew OT - STEPBible.org CC BY.txt",
        "Translators Amalgamated OT+NT/TAHOT Job-Sng - Translators Amalgamated Hebrew OT - STEPBible.org CC BY.txt",
        "Translators Amalgamated OT+NT/TAHOT Isa-Mal - Translators Amalgamated Hebrew OT - STEPBible.org CC BY.txt",
        "Translators Amalgamated OT+NT/TAGNT Mat-Jhn - Translators Amalgamated Greek NT - STEPBible.org CC-BY.txt",
        "Translators Amalgamated OT+NT/TAGNT Act-Rev - Translators Amalgamated Greek NT - STEPBible.org CC-BY.txt",
    ];

    private static readonly string[] LexiconFiles =
    [
        "Lexicons/TBESH - Translators Brief lexicon of Extended Strongs for Hebrew - STEPBible.org CC BY.txt",
        "Lexicons/TBESG - Translators Brief lexicon of Extended Strongs for Greek - STEPBible.org CC BY.txt",
    ];

    private readonly WordStudyRepository _repo;
    private readonly HttpClient _http;
    private readonly SemaphoreSlim _once = new(1, 1);

    public WordStudyImporter(WordStudyRepository repo, HttpClient http)
    {
        _repo = repo;
        _http = http;
    }

    public async Task EnsureImportedAsync(CancellationToken ct = default)
    {
        await _once.WaitAsync(ct).ConfigureAwait(false);
        var folder = Path.Combine(Path.GetTempPath(), $"lumencue-wordstudy-{Guid.NewGuid():N}");
        try
        {
            if (!await _repo.IsReadyAsync().ConfigureAwait(false)) await ImportStepAsync(folder, ct).ConfigureAwait(false);
            if (!await _repo.IsKjvReadyAsync().ConfigureAwait(false)) await TryImportKjvAsync(ct).ConfigureAwait(false);
        }
        finally
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
            _once.Release();
        }
    }

    // The KJV wording is extra: without it the words still show with STEP's English, and the next verse tries again.
    private async Task TryImportKjvAsync(CancellationToken ct)
    {
        try
        {
            using var response = await _http.GetAsync(KjvZip, ct).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            var bytes = await response.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false);
            using var zip = new ZipArchive(new MemoryStream(bytes), ZipArchiveMode.Read);
            var phrases = new List<KjvPhrase>();
            foreach (var entry in zip.Entries.Where(e => e.Name.EndsWith(".usfm", StringComparison.OrdinalIgnoreCase)))
            {
                var code = KjvFileBook().Match(entry.Name);
                if (!code.Success || !BibleBooks.IdToName.TryGetValue(code.Groups[1].Value, out var book)) continue;
                using var reader = new StreamReader(entry.Open());
                phrases.AddRange(KjvUsfm.ReadBook(book, ReadLines(reader)));
            }
            await _repo.ImportKjvAsync(phrases).ConfigureAwait(false);
            Log.Information("Word study: KJV wording loaded ({Count} phrases)", phrases.Count);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Log.Warning(ex, "Word study: KJV wording could not be loaded; STEP's English is shown instead");
        }
    }

    private static IEnumerable<string> ReadLines(StreamReader reader)
    {
        while (reader.ReadLine() is { } line) yield return line;
    }

    private async Task ImportStepAsync(string folder, CancellationToken ct)
    {
            // Every file is downloaded before anything is saved, so a dropped connection leaves nothing half loaded.
            Directory.CreateDirectory(folder);
            var downloads = WordFiles.Concat(LexiconFiles)
                .Select((file, i) => DownloadAsync(file, Path.Combine(folder, $"{i}.txt"), ct))
                .ToArray();
            var paths = await Task.WhenAll(downloads).ConfigureAwait(false);

            var wordPaths = paths[..WordFiles.Length];
            var lexiconPaths = paths[WordFiles.Length..];
            await _repo.ImportAsync(
                wordPaths.SelectMany(File.ReadLines).Select(StepBibleTsv.TryParseWord).OfType<OriginalWord>(),
                lexiconPaths.SelectMany(File.ReadLines).Select(StepBibleTsv.TryParseLexicon).OfType<LexiconEntry>()
                    .DistinctBy(e => e.Strong)).ConfigureAwait(false);
            Log.Information("Word study ready: Hebrew and Greek words loaded from STEP Bible");
    }

    [GeneratedRegex(@"^\d+-([1-4A-Z]{3})", RegexOptions.IgnoreCase)]
    private static partial Regex KjvFileBook();

    private async Task<string> DownloadAsync(string file, string path, CancellationToken ct)
    {
        using var response = await _http.GetAsync(Repository + Uri.EscapeDataString(file).Replace("%2F", "/"),
            HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        await using var source = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        await using var target = File.Create(path);
        await source.CopyToAsync(target, ct).ConfigureAwait(false);
        return path;
    }
}
