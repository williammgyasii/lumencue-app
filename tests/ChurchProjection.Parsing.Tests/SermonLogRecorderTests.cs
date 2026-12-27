using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reactive.Subjects;
using ChurchProjection.Core.Models.Slides;
using ChurchProjection.Core.Services;
using ChurchProjection.Infrastructure.Services;
using Xunit;

namespace ChurchProjection.Parsing.Tests;

public sealed class SermonLogRecorderTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "sermonlog-" + Guid.NewGuid().ToString("N"));
    private readonly Subject<TranscriptionSegment> _heard = new();
    private readonly Subject<IReadOnlyList<AiSuggestion>> _suggested = new();
    private readonly Subject<Slide> _live = new();
    private static readonly DateTimeOffset At = new(2026, 12, 20, 10, 30, 0, TimeSpan.FromHours(-5));

    private SermonLogRecorder Start(string folder) =>
        new(folder, _heard, _suggested, _live, () => At);

    [Fact]
    public void WHEN_he_speaks_the_app_suggests_and_the_verse_goes_live_THEN_all_three_land_in_one_file_in_order()
    {
        using var recorder = Start(_folder);

        _heard.OnNext(new TranscriptionSegment("turn to Romans eight", At, 1f));
        _suggested.OnNext([new AiSuggestion("rom-8", "Romans 8:1", "", "KJV", 0.8, "reference")]);
        _live.OnNext(new Slide { Type = SlideType.Scripture, Title = "Romans 8:1", Body = "There is therefore" });

        var file = Assert.Single(Directory.GetFiles(_folder, "*.jsonl"));
        Assert.Equal("2026-12-20_1030.jsonl", Path.GetFileName(file));
        var kinds = File.ReadAllLines(file).Select(l => System.Text.Json.JsonDocument.Parse(l)
            .RootElement.GetProperty("kind").GetString());
        Assert.Equal(["heard", "detected", "live"], kinds);
    }

    [Fact]
    public void WHEN_nothing_happens_THEN_no_file_is_made()
    {
        using var recorder = Start(_folder);
        _live.OnNext(Slide.Blank());

        Assert.False(Directory.Exists(_folder) && Directory.GetFiles(_folder).Length > 0);
    }

    [Fact]
    public void WHEN_the_folder_cannot_be_written_THEN_the_service_carries_on()
    {
        var blocker = Path.Combine(Path.GetTempPath(), "sermonlog-file-" + Guid.NewGuid().ToString("N"));
        File.WriteAllText(blocker, "not a folder");
        try
        {
            using var recorder = Start(Path.Combine(blocker, "transcripts"));
            _heard.OnNext(new TranscriptionSegment("still preaching", At, 1f));
            _heard.OnNext(new TranscriptionSegment("and still preaching", At, 1f));
        }
        finally { File.Delete(blocker); }
    }

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
    }
}
