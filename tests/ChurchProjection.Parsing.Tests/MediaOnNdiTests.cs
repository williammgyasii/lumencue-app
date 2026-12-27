using System.Collections.ObjectModel;
using System.Reactive.Disposables;
using System.Reactive.Linq;
using System.Reactive.Subjects;
using Avalonia;
using Avalonia.Headless;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using ChurchProjection.Core.Models.Projection;
using ChurchProjection.Core.WordStudy;
using ChurchProjection.Core.Models.Theme;
using ChurchProjection.Core.Services;
using ChurchProjection.Infrastructure.Services;
using ChurchProjection.UI.Services;
using ChurchProjection.UI.Services.Video;
using ChurchProjection.UI.ViewModels;
using ChurchProjection.UI.ViewModels.Operator;
using Xunit;

namespace ChurchProjection.Parsing.Tests;

[Collection("Headless UI")]
public class MediaOnNdiTests
{
    private const string Ndi = "ndi";
    private static readonly AnnouncementMedia Clip = new() { Name = "clip", Path = "/tmp/clip.mp4", Kind = AnnouncementMediaKind.Video };

    private sealed class FakeMedia : IAnnouncementService
    {
        private readonly Dictionary<string, AnnouncementMedia> _live = [];
        public Subject<Bitmap?> Frames { get; } = new();
        public IReadOnlyList<AnnouncementMedia> Items => [];
        public IObservable<IReadOnlyList<AnnouncementMedia>> ItemsChanged => Observable.Never<IReadOnlyList<AnnouncementMedia>>();
        public IReadOnlyList<MediaCollection> Collections => [];
        public IObservable<IReadOnlyList<MediaCollection>> CollectionsChanged => Observable.Never<IReadOnlyList<MediaCollection>>();
        public IObservable<(string Target, AnnouncementMedia? Item)> LiveChanged => Observable.Never<(string, AnnouncementMedia?)>();
        public IReadOnlyList<AudioOutputOption> AudioDevices => [];
        public string AudioDeviceId => string.Empty;
        public AnnouncementMedia? GetLive(string target) => _live.GetValueOrDefault(target);
        public IObservable<Bitmap?> FrameFor(string screenKey) => Frames;
        public void Select(string target, AnnouncementMedia? item)
        {
            if (item is null) _live.Remove(target);
            else _live[target] = item;
        }
        public Dictionary<string, int> Volumes { get; } = [];
        public IDisposable ListenAudio(string screenKey, Action<MediaAudioBlock> listener) => Disposable.Empty;
        public PlaybackStatus? ReadPlayback(string target) => null;
        public Task LoadAsync() => Task.CompletedTask;
        public Task<MediaCollection> CreateCollectionAsync(string name) => throw new NotSupportedException();
        public Task DeleteCollectionAsync(string collectionId) => throw new NotSupportedException();
        public Task MoveToCollectionAsync(string mediaId, string? collectionId) => throw new NotSupportedException();
        public Task<AnnouncementMedia?> AddAsync(string path, string? collectionId = null) => throw new NotSupportedException();
        public Task RemoveAsync(AnnouncementMedia item) => throw new NotSupportedException();
        public void SetAudioDevice(string deviceId) { }
        public void SetPaused(string target, bool paused) { }
        public void Seek(string target, double fraction) { }
        public void SkipSeconds(string target, double seconds) { }
        public void SetVolume(string target, int volume) => Volumes[target] = volume;
    }

    private static async Task OnUi(Action body)
    {
        using var session = HeadlessUnitTestSession.StartNew(typeof(HeadlessRenderApp));
        await session.Dispatch(body, CancellationToken.None);
    }

    [Fact]
    public Task NDI_is_in_Send_to_while_it_is_on_and_leaves_when_it_is_off() => OnUi(() =>
    {
        var ndi = new OutputRow(Ndi, OutputKind.Ndi, "NDI (OBS)", null, []) { IsActive = true };
        using var media = new MediaPlaybackViewModel(new FakeMedia(), new ObservableCollection<OutputRow> { ndi });
        Assert.Equal(["All screens", "NDI (OBS)"], media.Targets.Select(t => t.Name));

        ndi.IsActive = false;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(["All screens"], media.Targets.Select(t => t.Name));
    });

    [Fact]
    public Task Text_going_live_clears_the_clip_on_all_screens_but_not_one_pinned_to_a_single_screen() => OnUi(() =>
    {
        var service = new FakeMedia();
        service.Select(MediaTarget.AllScreens, Clip);
        service.Select("lobby", Clip);
        using var media = new MediaPlaybackViewModel(service, []);

        media.MakeWayForText();

        Assert.Null(service.GetLive(MediaTarget.AllScreens));
        Assert.Same(Clip, service.GetLive("lobby"));
    });

    private static OutputRow Screen(string key, OutputKind kind) => new(key, kind, key, null, []) { IsActive = true };

    private static void Pick(MediaPlaybackViewModel media, string key) =>
        media.SelectedTarget = media.Targets.Single(t => t.Key == key);

    [Fact]
    public Task Picking_another_screen_in_Send_to_takes_the_playing_video_there() => OnUi(() =>
    {
        var service = new FakeMedia();
        using var media = new MediaPlaybackViewModel(service, [Screen(Ndi, OutputKind.Ndi), Screen("lobby", OutputKind.Ndi)]);
        service.Select(MediaTarget.AllScreens, Clip);
        media.Volume = 40;

        Pick(media, "lobby");
        Assert.Null(service.GetLive(MediaTarget.AllScreens));
        Assert.Same(Clip, service.GetLive("lobby"));
        Assert.Equal(40, service.Volumes["lobby"]);

        Pick(media, MediaTarget.AllScreens);
        Assert.Same(Clip, service.GetLive(MediaTarget.AllScreens));
        Assert.Null(service.GetLive("lobby"));
    });

    [Fact]
    public Task Picking_a_screen_that_has_its_own_media_only_shows_its_controls() => OnUi(() =>
    {
        var service = new FakeMedia();
        var loop = new AnnouncementMedia { Name = "loop", Path = "/tmp/loop.mp4", Kind = AnnouncementMediaKind.Video };
        using var media = new MediaPlaybackViewModel(service, [Screen("lobby", OutputKind.Ndi)]);
        service.Select(MediaTarget.AllScreens, Clip);
        service.Select("lobby", loop);

        Pick(media, "lobby");

        Assert.Same(Clip, service.GetLive(MediaTarget.AllScreens));
        Assert.Same(loop, service.GetLive("lobby"));
    });

    [Fact]
    public Task A_picture_stays_where_it_is_when_another_screen_is_picked() => OnUi(() =>
    {
        var service = new FakeMedia();
        var picture = new AnnouncementMedia { Name = "slide", Path = "/tmp/slide.png", Kind = AnnouncementMediaKind.Image };
        using var media = new MediaPlaybackViewModel(service, [Screen("lobby", OutputKind.Ndi)]);
        service.Select(MediaTarget.AllScreens, picture);

        Pick(media, "lobby");

        Assert.Same(picture, service.GetLive(MediaTarget.AllScreens));
        Assert.Null(service.GetLive("lobby"));
    });

    [Fact]
    public Task A_screen_turning_off_never_throws_its_video_onto_the_others() => OnUi(() =>
    {
        var service = new FakeMedia();
        var ndi = Screen(Ndi, OutputKind.Ndi);
        using var media = new MediaPlaybackViewModel(service, [ndi]);
        Pick(media, Ndi);
        service.Select(Ndi, Clip);

        ndi.IsActive = false;
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(MediaTarget.AllScreens, media.SelectedTarget?.Key);
        Assert.Null(service.GetLive(MediaTarget.AllScreens));
    });

    [Fact]
    public Task A_clip_goes_straight_to_NDI_only_while_nothing_is_drawn_over_it() => OnUi(() =>
    {
        var service = new FakeMedia();
        var layers = new LayerService();
        using var feed = new ProjectorViewModel(new ProjectionService(), new NdiCaptureCanvasTests.OneTheme(new Theme()),
            announcements: service, screenKey: Ndi, layers: layers);
        Assert.Null(feed.FullScreenClipFrame);

        var frame = new WriteableBitmap(new PixelSize(4, 4), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Opaque);
        service.Frames.OnNext(frame);
        Dispatcher.UIThread.RunJobs();
        Assert.Same(frame, feed.FullScreenClipFrame);

        layers.SetWord(new WordStrip("שָׁמַר", "shamar", "to keep", ""));
        Dispatcher.UIThread.RunJobs();
        Assert.Null(feed.FullScreenClipFrame);

        layers.SetWord(null);
        Dispatcher.UIThread.RunJobs();
        Assert.Same(frame, feed.FullScreenClipFrame);
    });

    [Theory]
    [InlineData(true, Ndi)]
    [InlineData(false, MediaTarget.AllScreens)]
    public void NDI_hears_the_clip_it_is_showing(bool hasItsOwn, string expected) =>
        Assert.Equal(expected, MediaAudioRoute.SourceFor(Ndi, key => key == Ndi && hasItsOwn));
}
