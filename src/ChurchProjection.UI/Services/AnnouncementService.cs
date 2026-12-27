using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reactive.Disposables;
using System.Reactive.Linq;
using System.Reactive.Subjects;
using System.Text.Json;
using System.Threading.Tasks;
using Avalonia.Media.Imaging;
using ChurchProjection.Core.Models.Projection;
using ChurchProjection.Infrastructure.Data;
using ChurchProjection.UI.Services.Video;
using ChurchProjection.UI.ViewModels.Operator;
using Serilog;

namespace ChurchProjection.UI.Services;

/// <summary>
/// Default <see cref="IAnnouncementService"/>. Persists the library + chosen audio device to settings,
/// loads still graphics directly and drives video clips through <see cref="VideoFramePlayerFactory"/>.
/// Each channel has a slot pointing at the clip it shows, so channels can run different announcements at
/// once, while the same announcement on several channels is one playback they share. Live selections
/// are intentionally NOT restored on startup, so launching the app never blasts audio unexpectedly.
/// </summary>
public sealed class AnnouncementService : IAnnouncementService, IDisposable
{
    private const string LibraryKey = "announcements_json";
    private const string CollectionsKey = "media_collections_json";
    private const string AudioDeviceKey = "announcement_audio_device";

    private static readonly string[] VideoExtensions = [".mp4", ".mov", ".m4v", ".webm", ".mkv", ".avi"];

    private readonly SettingsRepository _settings;
    private readonly List<AnnouncementMedia> _items = [];
    private readonly List<MediaCollection> _collections = [];
    private readonly BehaviorSubject<IReadOnlyList<AnnouncementMedia>> _itemsChanged;
    private readonly BehaviorSubject<IReadOnlyList<MediaCollection>> _collectionsChanged;
    private readonly Subject<(string, AnnouncementMedia?)> _liveChanged = new();
    private readonly ConcurrentDictionary<string, ChannelSlot> _slots = new();

    private readonly Dictionary<string, Action<MediaAudioBlock>> _audioListeners = [];

    private readonly Func<VideoPlayRequest, Action<Bitmap>, IVideoFramePlayer> _startVideo;

    private string _audioDeviceId = string.Empty;

    public AnnouncementService(SettingsRepository settings,
        Func<VideoPlayRequest, Action<Bitmap>, IVideoFramePlayer>? startVideo = null)
    {
        _settings = settings;
        _startVideo = startVideo ?? VideoFramePlayerFactory.Start;
        _itemsChanged = new BehaviorSubject<IReadOnlyList<AnnouncementMedia>>(Snapshot());
        _collectionsChanged = new BehaviorSubject<IReadOnlyList<MediaCollection>>(CollectionsSnapshot());
        AudioDevices = VideoFramePlayerFactory.EnumerateAudioDevices();
    }

    public IReadOnlyList<AnnouncementMedia> Items => Snapshot();
    public IObservable<IReadOnlyList<AnnouncementMedia>> ItemsChanged => _itemsChanged;
    public IReadOnlyList<MediaCollection> Collections => CollectionsSnapshot();
    public IObservable<IReadOnlyList<MediaCollection>> CollectionsChanged => _collectionsChanged;
    public IObservable<(string Target, AnnouncementMedia? Item)> LiveChanged => _liveChanged;
    public IReadOnlyList<AudioOutputOption> AudioDevices { get; }
    public string AudioDeviceId => _audioDeviceId;

    public async Task LoadAsync()
    {
        try
        {
            var json = await _settings.GetAsync(LibraryKey);
            if (!string.IsNullOrWhiteSpace(json))
            {
                var saved = JsonSerializer.Deserialize<List<AnnouncementMedia>>(json);
                if (saved is not null)
                {
                    _items.Clear();
                    _items.AddRange(saved.Where(i => !string.IsNullOrWhiteSpace(i.Path)));
                }
            }
            _itemsChanged.OnNext(Snapshot());

            var collectionsJson = await _settings.GetAsync(CollectionsKey);
            if (!string.IsNullOrWhiteSpace(collectionsJson))
            {
                var savedCollections = JsonSerializer.Deserialize<List<MediaCollection>>(collectionsJson);
                if (savedCollections is not null)
                {
                    _collections.Clear();
                    _collections.AddRange(savedCollections.Where(c => !string.IsNullOrWhiteSpace(c.Name)));
                }
            }
            _collectionsChanged.OnNext(CollectionsSnapshot());

            _audioDeviceId = await _settings.GetAsync(AudioDeviceKey) ?? string.Empty;
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Failed to load announcements");
        }
    }

    public async Task<AnnouncementMedia?> AddAsync(string path, string? collectionId = null)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return null;

        // Don't duplicate a file that's already in the library — reuse the existing tile instead.
        var existing = MediaLibrary.FindByPath(_items, path);
        if (existing is not null) return existing;

        var ext = Path.GetExtension(path).ToLowerInvariant();
        var item = new AnnouncementMedia
        {
            Name = Path.GetFileNameWithoutExtension(path),
            Path = path,
            Kind = VideoExtensions.Contains(ext) ? AnnouncementMediaKind.Video : AnnouncementMediaKind.Image,
            CollectionId = string.IsNullOrWhiteSpace(collectionId) ? null : collectionId,
        };

        _items.Add(item);
        _itemsChanged.OnNext(Snapshot());
        await PersistAsync();
        return item;
    }

    public async Task<MediaCollection> CreateCollectionAsync(string name)
    {
        var trimmed = (name ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(trimmed)) trimmed = "New folder";

        // Reuse an existing folder with the same name (case-insensitive) rather than creating a twin.
        var existing = _collections.FirstOrDefault(
            c => string.Equals(c.Name, trimmed, StringComparison.OrdinalIgnoreCase));
        if (existing is not null) return existing;

        var collection = new MediaCollection { Name = trimmed };
        _collections.Add(collection);
        _collectionsChanged.OnNext(CollectionsSnapshot());
        await PersistCollectionsAsync();
        return collection;
    }

    public async Task DeleteCollectionAsync(string collectionId)
    {
        if (string.IsNullOrWhiteSpace(collectionId)) return;

        var removed = _collections.RemoveAll(c => c.Id == collectionId);
        if (removed == 0) return;

        var moved = false;
        foreach (var item in _items)
        {
            if (item.CollectionId != collectionId) continue;
            item.CollectionId = null;
            moved = true;
        }

        _collectionsChanged.OnNext(CollectionsSnapshot());
        await PersistCollectionsAsync();
        if (moved)
        {
            _itemsChanged.OnNext(Snapshot());
            await PersistAsync();
        }
    }

    public async Task MoveToCollectionAsync(string mediaId, string? collectionId)
    {
        var item = _items.FirstOrDefault(i => i.Id == mediaId);
        if (item is null) return;

        var target = string.IsNullOrWhiteSpace(collectionId) ? null : collectionId;
        if (item.CollectionId == target) return;

        item.CollectionId = target;
        _itemsChanged.OnNext(Snapshot());
        await PersistAsync();
    }

    public async Task RemoveAsync(AnnouncementMedia item)
    {
        if (!_items.Remove(item)) return;

        // Clear it from any channel where it is currently live.
        foreach (var kv in _slots.ToArray())
            if (kv.Value.Clip?.Item.Id == item.Id)
                Select(kv.Key, null);

        _itemsChanged.OnNext(Snapshot());
        await PersistAsync();
    }

    public AnnouncementMedia? GetLive(string target) =>
        _slots.TryGetValue(Key(target), out var slot) ? slot.Clip?.Item : null;

    public IObservable<Bitmap?> FrameFor(string screenKey)
    {
        var key = Key(screenKey);
        var allFrame = GetSlot(MediaTarget.AllScreens).Frame;

        // The All-screens target shows only its own stream; an individual screen shows its
        // screen-specific media when set, otherwise falls back to whatever is sent to All.
        if (key == MediaTarget.AllScreens) return allFrame;

        return Observable
            .CombineLatest(GetSlot(key).Frame, allFrame, (own, all) => own ?? all)
            .DistinctUntilChanged();
    }

    public IDisposable ListenAudio(string screenKey, Action<MediaAudioBlock> listener)
    {
        _audioListeners[Key(screenKey)] = listener;
        RouteAudio();
        return Disposable.Create(() =>
        {
            _audioListeners.Remove(Key(screenKey));
            RouteAudio();
        });
    }

    /// <summary>Points each clip's sound at the listening screens that are showing that clip.</summary>
    private void RouteAudio()
    {
        foreach (var clip in LiveClips())
        {
            Action<MediaAudioBlock>? heardBy = null;
            foreach (var (screen, listener) in _audioListeners)
                if (GetSlot(MediaAudioRoute.SourceFor(screen, s => GetLive(s) is not null)).Clip == clip)
                    heardBy += listener;
            clip.Player?.SetAudioListener(heardBy);
        }
    }

    public void Select(string target, AnnouncementMedia? item)
    {
        var id = Key(target);
        if (item is null) Leave(id);
        else Show(id, item);
        RouteAudio();
    }

    /// <summary>
    /// Puts the item on a target. If it is already playing on another one the target joins that playback, so
    /// there is one picture and one sound; if it is already here, or has finished, it starts over.
    /// </summary>
    private void Show(string id, AnnouncementMedia item)
    {
        var slot = GetSlot(id);
        var clip = LiveClips().FirstOrDefault(c => c.Item.Id == item.Id);
        var startOver = clip is null || clip == slot.Clip || clip.HasFinished;
        clip ??= new LiveClip(item);

        if (slot.Clip != clip) Detach(slot);
        slot.Clip = clip;
        clip.Slots.Add(slot);
        _liveChanged.OnNext((id, item));

        if (startOver) Start(clip, slot.Volume);
        else slot.Frame.OnNext(clip.Frame);
        slot.Volume = clip.Volume;

        // All screens covers every screen, so a single-screen copy of the same clip has nothing left to add.
        if (id != MediaTarget.AllScreens) return;
        foreach (var (key, other) in _slots)
            if (other != slot && other.Clip == clip)
                Leave(key);
    }

    private void Leave(string id)
    {
        var slot = GetSlot(id);
        Detach(slot);
        _liveChanged.OnNext((id, null));
        slot.Frame.OnNext(null);
    }

    /// <summary>Takes a slot off its clip; the last one to go stops the clip.</summary>
    private static void Detach(ChannelSlot slot)
    {
        if (slot.Clip is not { } clip) return;
        slot.Clip = null;
        clip.Slots.Remove(slot);
        if (clip.Slots.Count == 0) clip.Stop();
    }

    private void Start(LiveClip clip, int volume)
    {
        clip.Stop();
        clip.Volume = volume;

        if (!File.Exists(clip.Item.Path))
        {
            Log.Warning("Announcement file missing: {Path}", clip.Item.Path);
            clip.Paint(null);
            return;
        }

        if (clip.Item.Kind == AnnouncementMediaKind.Video)
        {
            var request = AnnouncementPlayback.RequestFor(clip.Item, _audioDeviceId, shareAudio: _audioListeners.Count > 0);
            var player = request is null ? null : _startVideo(request, clip.Paint);
            if (player is { IsRunning: true })
            {
                player.Volume = volume;
                clip.Player = player;
            }
            else
            {
                player?.Dispose();
                clip.Paint(null);
            }
        }
        else
        {
            try
            {
                clip.Image = new Bitmap(clip.Item.Path);
                clip.Paint(clip.Image);
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "Failed to load announcement image {Path}", clip.Item.Path);
                clip.Paint(null);
            }
        }
    }

    private List<LiveClip> LiveClips() =>
        _slots.Values.Select(s => s.Clip).OfType<LiveClip>().Distinct().ToList();

    public void SetAudioDevice(string deviceId)
    {
        _audioDeviceId = deviceId ?? string.Empty;
        foreach (var clip in LiveClips())
            clip.Player?.SetAudioDevice(_audioDeviceId);
        _ = _settings.SetAsync(AudioDeviceKey, _audioDeviceId);
    }

    public void SetPaused(string target, bool paused)
    {
        if (_slots.TryGetValue(Key(target), out var slot))
            slot.Clip?.Player?.SetPaused(paused);
    }

    public void Seek(string target, double fraction)
    {
        if (_slots.TryGetValue(Key(target), out var slot) && slot.Clip?.Player is { } p)
            p.Position = (float)Math.Clamp(fraction, 0, 1);
    }

    public void SkipSeconds(string target, double seconds)
    {
        if (_slots.TryGetValue(Key(target), out var slot) && slot.Clip?.Player is { LengthMs: > 0 } p)
        {
            var to = p.TimeMs + (long)(seconds * 1000);
            p.Position = (float)Math.Clamp((double)to / p.LengthMs, 0, 1);
        }
    }

    public void SetVolume(string target, int volume)
    {
        var slot = GetSlot(Key(target));
        slot.Volume = Math.Clamp(volume, 0, 100);
        if (slot.Clip is not { } clip) return;

        clip.Volume = slot.Volume;
        foreach (var sharing in clip.Slots) sharing.Volume = slot.Volume;
        if (clip.Player is { } p) p.Volume = slot.Volume;
    }

    public PlaybackStatus? ReadPlayback(string target)
    {
        if (!_slots.TryGetValue(Key(target), out var slot) || slot.Clip is not { } clip) return null;

        if (clip.Player is { } p)
            return new PlaybackStatus(true, p.IsPaused, p.Position, p.TimeMs, p.LengthMs, p.Volume);

        // A still image is live: no transport, but report it so the UI can show a Stop control.
        return new PlaybackStatus(false, false, 0, 0, 0, slot.Volume);
    }

    private ChannelSlot GetSlot(string id) => _slots.GetOrAdd(id, _ => new ChannelSlot());

    private static string Key(string? target) =>
        string.IsNullOrEmpty(target) ? MediaTarget.AllScreens : target;

    private async Task PersistAsync()
    {
        try
        {
            await _settings.SetAsync(LibraryKey, JsonSerializer.Serialize(_items));
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Failed to persist announcements");
        }
    }

    private async Task PersistCollectionsAsync()
    {
        try
        {
            await _settings.SetAsync(CollectionsKey, JsonSerializer.Serialize(_collections));
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Failed to persist media collections");
        }
    }

    private List<AnnouncementMedia> Snapshot() => [.. _items];

    private List<MediaCollection> CollectionsSnapshot() => [.. _collections];

    public void Dispose()
    {
        foreach (var clip in LiveClips())
            clip.Stop();
    }

    /// <summary>Per-channel state: the clip it shows (maybe shared with other channels) and its frame stream.</summary>
    private sealed class ChannelSlot
    {
        public BehaviorSubject<Bitmap?> Frame { get; } = new(null);
        public LiveClip? Clip { get; set; }
        public int Volume { get; set; } = 100;
    }

    /// <summary>One playback, painted on every channel that shows it.</summary>
    private sealed class LiveClip(AnnouncementMedia item)
    {
        private const int EndSlackMs = 250;

        public AnnouncementMedia Item { get; } = item;
        public HashSet<ChannelSlot> Slots { get; } = [];
        public IVideoFramePlayer? Player { get; set; }
        public Bitmap? Image { get; set; }
        public Bitmap? Frame { get; private set; }
        public int Volume { get; set; } = 100;

        /// <summary>At (or within a moment of) the end. A negative time is LibVLC having no position to give.</summary>
        public bool HasFinished =>
            Player is { LengthMs: > 0 } p && (p.TimeMs < 0 || p.TimeMs >= p.LengthMs - EndSlackMs);

        public void Paint(Bitmap? frame)
        {
            Frame = frame;
            foreach (var slot in Slots) slot.Frame.OnNext(frame);
        }

        public void Stop()
        {
            Player?.Dispose();
            Player = null;
            SafeBitmapDisposal.Retire(Image);
            Image = null;
        }
    }
}
