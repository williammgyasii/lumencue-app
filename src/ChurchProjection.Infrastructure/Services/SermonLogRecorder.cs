using System.Reactive.Disposables;
using ChurchProjection.Core.Models.Slides;
using ChurchProjection.Core.Services;
using Serilog;

namespace ChurchProjection.Infrastructure.Services;

/// <summary>
/// Appends the <see cref="SermonLog"/> lines for one app session to
/// <c>{folder}/yyyy-MM-dd_HHmm.jsonl</c>, made on the first line. A failed write is logged once
/// and never reaches the service: projection and listening carry on.
/// </summary>
public sealed class SermonLogRecorder : IDisposable
{
    private readonly string _folder;
    private readonly Func<DateTimeOffset> _clock;
    private readonly SermonLog _log = new();
    private readonly object _gate = new();
    private readonly CompositeDisposable _subscriptions = new();
    private string? _path;
    private bool _failed;

    public SermonLogRecorder(
        string folder,
        IObservable<TranscriptionSegment> heard,
        IObservable<IReadOnlyList<AiSuggestion>> suggested,
        IObservable<Slide> live,
        Func<DateTimeOffset>? clock = null)
    {
        _folder = folder;
        _clock = clock ?? (() => DateTimeOffset.Now);

        _subscriptions.Add(heard.Subscribe(s => Write(() => _log.Heard(_clock(), s.Text))));
        _subscriptions.Add(suggested.Subscribe(list =>
        {
            foreach (var suggestion in list)
                Write(() => _log.Detected(_clock(), suggestion));
        }));
        _subscriptions.Add(live.Subscribe(slide => Write(() => _log.Live(_clock(), slide))));
    }

    private void Write(Func<string?> line)
    {
        lock (_gate)
        {
            if (_failed) return;
            try
            {
                var text = line();
                if (text is null) return;
                if (_path is null)
                {
                    Directory.CreateDirectory(_folder);
                    _path = Path.Combine(_folder, $"{_clock():yyyy-MM-dd_HHmm}.jsonl");
                    Log.Information("Sermon log: writing {Path}", _path);
                }
                File.AppendAllText(_path, text + Environment.NewLine);
            }
            catch (Exception ex)
            {
                _failed = true;
                Log.Warning(ex, "Sermon log stopped: could not write to {Folder}", _folder);
            }
        }
    }

    public void Dispose() => _subscriptions.Dispose();
}
