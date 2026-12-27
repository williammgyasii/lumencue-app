using System.Runtime.InteropServices;
using LibVLCSharp.Shared;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using Serilog;

namespace ChurchProjection.UI.Services.Video;

/// <summary>
/// Takes a clip's sound from LibVLC so it can be heard on this computer and sent to NDI as well.
/// LibVLC stops playing sound itself once it hands it over, so this plays it too. It is only used
/// while NDI is on; otherwise LibVLC plays the clip the usual way.
/// </summary>
internal sealed class VlcSharedSound : IDisposable
{
    private const int SampleRate = 48000;
    private const int Channels = 2;
    private const int BytesPerFrame = Channels * sizeof(short);
    private const int LocalLatencyMs = 100;
    private const long LocalLeadUs = LocalLatencyMs * 1000;

    private sealed record Block(byte[] Pcm, long DueUs)
    {
        public bool PlayedLocally { get; set; }
    }

    private readonly LibVLC _vlc;
    private readonly object _lock = new();
    private readonly LinkedList<Block> _queue = new();
    private readonly BufferedWaveProvider _local;
    private readonly Thread _thread;
    private float[] _planar = [];
    private IWavePlayer _speaker;
    private Action<MediaAudioBlock>? _listener;
    private long _pausedAtUs = -1;
    private volatile bool _stopped;

    // Held so the garbage collector can't free delegates LibVLC still calls.
    private readonly MediaPlayer.LibVLCAudioPlayCb _play;
    private readonly MediaPlayer.LibVLCAudioPauseCb _pause;
    private readonly MediaPlayer.LibVLCAudioResumeCb _resume;
    private readonly MediaPlayer.LibVLCAudioFlushCb _flush;
    private readonly MediaPlayer.LibVLCAudioDrainCb _drain;

    /// <summary>Null when this computer's sound output can't be opened: LibVLC then plays the clip itself and NDI gets no sound.</summary>
    public static VlcSharedSound? TryAttach(MediaPlayer player, LibVLC vlc, string? deviceId,
        Func<string?, IWaveProvider, IWavePlayer>? openSpeaker = null)
    {
        try
        {
            return new VlcSharedSound(player, vlc, deviceId, openSpeaker ?? OpenSpeaker);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Clip sound can't be shared with NDI on this computer; it plays here only");
            return null;
        }
    }

    private readonly Func<string?, IWaveProvider, IWavePlayer> _openSpeaker;

    private VlcSharedSound(MediaPlayer player, LibVLC vlc, string? deviceId, Func<string?, IWaveProvider, IWavePlayer> openSpeaker)
    {
        _vlc = vlc;
        _openSpeaker = openSpeaker;
        _local = new BufferedWaveProvider(new WaveFormat(SampleRate, 16, Channels))
        {
            BufferDuration = TimeSpan.FromSeconds(5),
            DiscardOnBufferOverflow = true,
        };
        _speaker = openSpeaker(deviceId, _local);

        _play = OnPlay;
        _pause = OnPause;
        _resume = OnResume;
        _flush = OnFlush;
        _drain = _ => { };
        player.SetAudioFormat("S16N", SampleRate, Channels);
        player.SetAudioCallbacks(_play, _pause, _resume, _flush, _drain);

        _speaker.Play();
        _thread = new Thread(Run) { IsBackground = true, Name = "LumenCue clip sound" };
        _thread.Start();
    }

    public void SetListener(Action<MediaAudioBlock>? listener) => Volatile.Write(ref _listener, listener);

    public void SetDevice(string? deviceId)
    {
        try
        {
            var next = _openSpeaker(deviceId, _local);
            lock (_lock)
            {
                _speaker.Dispose();
                _speaker = next;
                if (_pausedAtUs < 0) _speaker.Play();
            }
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Couldn't move clip sound to the chosen device");
        }
    }

    private static IWavePlayer OpenSpeaker(string? deviceId, IWaveProvider source)
    {
        using var devices = new MMDeviceEnumerator();
        MMDevice? device = null;
        if (!string.IsNullOrWhiteSpace(deviceId))
        {
            try { device = devices.GetDevice(deviceId); }
            catch (Exception ex) { Log.Debug(ex, "Saved sound device is gone; using the default"); }
        }
        device ??= devices.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
        var speaker = new WasapiOut(device, AudioClientShareMode.Shared, useEventSync: false, LocalLatencyMs);
        speaker.Init(source);
        return speaker;
    }

    private void OnPlay(IntPtr data, IntPtr samples, uint count, long pts)
    {
        var pcm = new byte[count * BytesPerFrame];
        Marshal.Copy(samples, pcm, 0, pcm.Length);
        lock (_lock) _queue.AddLast(new Block(pcm, pts));
    }

    private void OnPause(IntPtr data, long pts)
    {
        lock (_lock)
        {
            _pausedAtUs = _vlc.Clock;
            _speaker.Pause();
        }
    }

    private void OnResume(IntPtr data, long pts)
    {
        lock (_lock)
        {
            if (_pausedAtUs < 0) return;
            // What was queued before the pause is now due that much later; LibVLC dates new sound itself.
            var shiftUs = _vlc.Clock - _pausedAtUs;
            for (var node = _queue.First; node is not null; node = node.Next)
                node.Value = node.Value with { DueUs = node.Value.DueUs + shiftUs };
            _pausedAtUs = -1;
            _speaker.Play();
        }
    }

    private void OnFlush(IntPtr data, long pts)
    {
        lock (_lock)
        {
            _queue.Clear();
            _local.ClearBuffer();
        }
    }

    private void Run()
    {
        while (!_stopped)
        {
            Thread.Sleep(5);
            while (TakeDue() is { } due)
                SendToListener(due.Pcm);
        }
    }

    /// <summary>Hands local sound over early enough to cover the speaker's delay, and returns the next block NDI should get now.</summary>
    private Block? TakeDue()
    {
        lock (_lock)
        {
            if (_pausedAtUs >= 0) return null;
            var now = _vlc.Clock;
            for (var node = _queue.First; node is not null && node.Value.DueUs - now <= LocalLeadUs; node = node.Next)
            {
                if (node.Value.PlayedLocally) continue;
                node.Value.PlayedLocally = true;
                _local.AddSamples(node.Value.Pcm, 0, node.Value.Pcm.Length);
            }

            if (_queue.First is not { } first || first.Value.DueUs > now) return null;
            _queue.RemoveFirst();
            return first.Value;
        }
    }

    private void SendToListener(byte[] pcm)
    {
        if (Volatile.Read(ref _listener) is not { } listener) return;
        var samples = MemoryMarshal.Cast<byte, short>(pcm);
        var frames = samples.Length / Channels;
        if (_planar.Length < samples.Length) _planar = new float[samples.Length];
        for (var i = 0; i < frames; i++)
            for (var c = 0; c < Channels; c++)
                _planar[c * frames + i] = samples[i * Channels + c] / 32768f;
        listener(new MediaAudioBlock(_planar, frames, frames, Channels, SampleRate));
    }

    /// <summary>Call after the player has stopped, so LibVLC no longer calls in.</summary>
    public void Dispose()
    {
        _stopped = true;
        _thread.Join();
        lock (_lock) _speaker.Dispose();
    }
}
