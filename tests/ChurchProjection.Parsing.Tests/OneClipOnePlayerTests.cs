using Avalonia;
using Avalonia.Headless;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using ChurchProjection.Core.Models.Projection;
using ChurchProjection.Infrastructure.Data;
using ChurchProjection.UI.Services;
using ChurchProjection.UI.Services.Video;
using Xunit;

namespace ChurchProjection.Parsing.Tests;

/// <summary>A clip on several screens is one playback: one picture, one sound, one position.</summary>
[Collection("Headless UI")]
public class OneClipOnePlayerTests
{
    private const string All = MediaTarget.AllScreens;
    private const string Ndi = "ndi";
    private const string Lobby = "display-2";

    private sealed class FakePlayer(Action<Bitmap> onFrame) : IVideoFramePlayer
    {
        public bool Disposed { get; private set; }
        public Action<MediaAudioBlock>? Listener { get; private set; }
        public bool IsRunning => !Disposed;
        public float Position { get; set; }
        public long TimeMs { get; set; }
        public long LengthMs => 60_000;
        public int Volume { get; set; } = 100;
        public bool IsPaused { get; private set; }
        public void SetPaused(bool paused) => IsPaused = paused;
        public void SetAudioDevice(string? deviceId) { }
        public void SetAudioListener(Action<MediaAudioBlock>? listener) => Listener = listener;
        public void Dispose() => Disposed = true;

        public Bitmap Paint()
        {
            var frame = new WriteableBitmap(new PixelSize(4, 4), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Opaque);
            onFrame(frame);
            return frame;
        }

        public void Sound() => Listener?.Invoke(new MediaAudioBlock(new float[2], 1, 1, 2, 48_000));
    }

    private sealed class Rig : IDisposable
    {
        private readonly List<string> _files = [];
        public List<FakePlayer> Started { get; } = [];
        public AnnouncementService Service { get; }
        public AnnouncementMedia Clip { get; }
        public AnnouncementMedia OtherClip { get; }
        public IEnumerable<FakePlayer> Playing => Started.Where(p => !p.Disposed);

        public Rig()
        {
            Service = new AnnouncementService(new SettingsRepository(null!), (_, onFrame) =>
            {
                var player = new FakePlayer(onFrame);
                Started.Add(player);
                return player;
            });
            Clip = NewClip();
            OtherClip = NewClip();
        }

        public Bitmap? Shown(string screen)
        {
            Bitmap? now = null;
            using (Service.FrameFor(screen).Subscribe(b => now = b)) return now;
        }

        private AnnouncementMedia NewClip()
        {
            var path = Path.GetTempFileName();
            _files.Add(path);
            return new AnnouncementMedia { Name = "clip", Path = path, Kind = AnnouncementMediaKind.Video };
        }

        public void Dispose()
        {
            Service.Dispose();
            foreach (var f in _files) File.Delete(f);
        }
    }

    private static async Task WithRig(Action<Rig> body)
    {
        using var session = HeadlessUnitTestSession.StartNew(typeof(HeadlessRenderApp));
        await session.Dispatch(() =>
        {
            using var rig = new Rig();
            body(rig);
        }, CancellationToken.None);
    }

    [Fact]
    public Task Sending_a_playing_clip_to_more_screens_joins_it_instead_of_starting_it_again() => WithRig(rig =>
    {
        rig.Service.Select(Ndi, rig.Clip);
        var frame = rig.Started[0].Paint();

        rig.Service.Select(Lobby, rig.Clip);
        Assert.Same(frame, rig.Shown(Lobby));

        rig.Service.Select(All, rig.Clip);
        Assert.Single(rig.Started);

        var next = rig.Started[0].Paint();
        Assert.All(new[] { Ndi, Lobby, All, "display-3" }, screen => Assert.Same(next, rig.Shown(screen)));
    });

    [Fact]
    public Task Sending_to_all_screens_takes_over_the_single_screen_copies_so_one_clear_stops_it() => WithRig(rig =>
    {
        rig.Service.Select(Ndi, rig.Clip);
        rig.Service.Select(All, rig.Clip);
        Assert.Null(rig.Service.GetLive(Ndi));

        rig.Service.Select(All, null);
        Assert.Empty(rig.Playing);
        Assert.Null(rig.Shown(Ndi));
    });

    [Fact]
    public Task Clearing_one_screen_leaves_the_clip_playing_on_the_other() => WithRig(rig =>
    {
        rig.Service.Select(Ndi, rig.Clip);
        rig.Service.Select(Lobby, rig.Clip);

        rig.Service.Select(Ndi, null);
        Assert.Single(rig.Playing);
        Assert.Null(rig.Shown(Ndi));

        rig.Service.Select(Lobby, null);
        Assert.Empty(rig.Playing);
    });

    [Fact]
    public Task Clicking_the_clip_again_where_it_is_playing_restarts_the_one_playback_everywhere() => WithRig(rig =>
    {
        rig.Service.Select(Ndi, rig.Clip);
        rig.Service.Select(Lobby, rig.Clip);

        rig.Service.Select(Ndi, rig.Clip);

        Assert.Equal(2, rig.Started.Count);
        var player = Assert.Single(rig.Playing);
        var frame = player.Paint();
        Assert.Same(frame, rig.Shown(Ndi));
        Assert.Same(frame, rig.Shown(Lobby));
    });

    [Fact]
    public Task A_clip_that_has_finished_starts_over_when_another_screen_joins() => WithRig(rig =>
    {
        rig.Service.Select(Ndi, rig.Clip);
        rig.Started[0].Position = 1f;
        rig.Started[0].TimeMs = 60_000;

        rig.Service.Select(Lobby, rig.Clip);

        Assert.Equal(2, rig.Started.Count);
        Assert.Single(rig.Playing);
    });

    [Fact]
    public Task Pause_and_volume_from_either_screen_drive_the_shared_clip() => WithRig(rig =>
    {
        rig.Service.Select(Ndi, rig.Clip);
        rig.Service.Select(Lobby, rig.Clip);

        rig.Service.SetPaused(Lobby, true);
        rig.Service.SetVolume(Lobby, 40);

        Assert.Equal(new PlaybackStatus(true, true, 0, 0, 60_000, 40), rig.Service.ReadPlayback(Ndi));

        rig.Service.Select(Ndi, rig.Clip);
        Assert.Equal(40, Assert.Single(rig.Playing).Volume);
    });

    [Fact]
    public Task NDI_hears_a_shared_clip_once() => WithRig(rig =>
    {
        var heard = 0;
        using var ndi = rig.Service.ListenAudio(Ndi, _ => heard++);
        rig.Service.Select(Ndi, rig.Clip);
        rig.Service.Select(Lobby, rig.Clip);
        rig.Started[0].Sound();
        Assert.Equal(1, heard);

        rig.Service.Select(All, rig.Clip);
        rig.Started[0].Sound();
        Assert.Equal(2, heard);
    });

    [Fact]
    public Task Different_clips_on_different_screens_still_play_separately() => WithRig(rig =>
    {
        rig.Service.Select(Lobby, rig.OtherClip);
        rig.Service.Select(All, rig.Clip);

        Assert.Equal(2, rig.Playing.Count());
        Assert.Same(rig.OtherClip, rig.Service.GetLive(Lobby));
    });
}
