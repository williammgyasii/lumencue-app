using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Loader;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using ChurchProjection.Core.Models.Theme;
using ChurchProjection.Core.Services;
using ChurchProjection.UI.Services.Video;
using ChurchProjection.UI.ViewModels;
using ChurchProjection.UI.Views;
using NewTek;
using NewTek.NDI;
using Serilog;

namespace ChurchProjection.UI.Services;

/// <summary>
/// Renders the program <see cref="ProjectorView"/> off-screen and streams BGRA frames over NDI.
/// Requires the native NDI runtime (libndi.dylib on Mac, Processing.NDI.Lib.x64.dll on Windows).
/// </summary>
public sealed class NdiOutputService : INdiOutputService
{
    private const int Width = (int)Theme.CanvasWidth;
    private const int Height = (int)Theme.CanvasHeight;
    private const int FpsNumerator = NdiCaptureWindowChrome.FpsNumerator;
    private const int FpsDenominator = NdiCaptureWindowChrome.FpsDenominator;
    private const string DefaultSourceName = "LumenCue Program";

    private static readonly object InitLock = new();
    private static int _ndiRefCount;
    private static bool _ndiInitialized;
    private static bool _windowsRuntimePrepared;
    private static bool _macRuntimePrepared;

    private Sender? _sender;
    private VideoFrame? _videoFrame;
    private RenderTargetBitmap? _captureBitmap;
    private byte[]? _captureBuffer;
    private bool _captureIsRgba;
    private double _captureScale = 1;
    private Control? _captureRoot;
    private Window? _captureWindow;
    private DispatcherTimer? _timer;
    private string _sourceName = DefaultSourceName;
    private bool _running;
    private ProjectorViewModel? _programFeed;
    private NdiPaintGate _paintGate = new();
    private const double HealthReportMs = 10_000;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private NdiHealthStats _health = new();
    private double _lastTickMs = -1;
    private double _lastReportMs;
    private int _receivers = -1;
    private bool _onProgram;
    private bool? _keepsAlpha;
    private bool _checkForEmptyFrame;
    private NdiMediaFrameSender? _clipSender;
    private WriteableBitmap? _lastClipFrame;
    private readonly object _audioLock = new();
    private long _audioFrames;

    public NdiOutputService()
    {
        ProbeAvailability();
    }

    public bool IsAvailable { get; private set; }
    public string? UnavailableReason { get; private set; }
    public bool IsRunning => _running;

    public string SourceName
    {
        get => _sourceName;
        set => _sourceName = string.IsNullOrWhiteSpace(value) ? DefaultSourceName : value.Trim();
    }

    public void Start(ProjectorViewModel programFeed)
    {
        if (_running) Stop();

        if (!EnsureNdiInitialized())
        {
            Log.Warning("NDI output not started: {Reason}", UnavailableReason);
            return;
        }

        try
        {
            _sender = new Sender(SourceName, clockVideo: NdiCaptureWindowChrome.ClockVideo, clockAudio: false);
            _videoFrame = new VideoFrame(Width, Height, 16f / 9f, FpsNumerator, FpsDenominator);
            _clipSender = new NdiMediaFrameSender(_sender, Width, Height);

            // Avalonia only renders controls attached to a shown window; a bare Measure/Arrange yields black frames.
            _captureWindow = new Window
            {
                Width = NdiCaptureWindowChrome.Width,
                Height = NdiCaptureWindowChrome.Height,
                Opacity = NdiCaptureWindowChrome.Opacity,
                ShowActivated = NdiCaptureWindowChrome.ShowActivated,
                ShowInTaskbar = NdiCaptureWindowChrome.ShowInTaskbar,
                IsHitTestVisible = NdiCaptureWindowChrome.IsHitTestVisible,
                WindowState = NdiCaptureWindowChrome.IsMinimized ? WindowState.Minimized : WindowState.Normal,
                SystemDecorations = SystemDecorations.None,
                CanResize = false,
                Background = Brushes.Black,
                Title = "LumenCue NDI",
                WindowStartupLocation = WindowStartupLocation.Manual,
                Position = new PixelPoint(-20000, -20000),
            };
            _captureWindow.Show();
            _captureScale = _captureWindow.RenderScaling;

            _captureRoot = NdiCaptureCanvas.Create(programFeed);

            _captureWindow.Content = new Panel
            {
                Width = Width,
                Height = Height,
                Background = Brushes.Black,
                Children = { _captureRoot },
            };
            _captureWindow.UpdateLayout();

            _captureBitmap = new RenderTargetBitmap(new PixelSize(Width, Height), new Vector(96, 96));
            _captureBuffer = new byte[Width * 4 * Height];
            _captureIsRgba = _captureBitmap.Format == PixelFormat.Rgba8888
                || (_captureBitmap.Format is null && OperatingSystem.IsMacOS());
            Log.Information("NDI capture pixel format {Format} (treat as RGBA: {Rgba})",
                _captureBitmap.Format, _captureIsRgba);

            _programFeed = programFeed;
            _paintGate = new NdiPaintGate();
            _health = new NdiHealthStats();
            _lastTickMs = -1;
            _lastReportMs = _clock.Elapsed.TotalMilliseconds;
            _receivers = -1;
            _onProgram = false;
            _keepsAlpha = null;
            _programFeed.PropertyChanged += OnProgramFeedChanged;

            _timer = new DispatcherTimer(TimeSpan.FromMilliseconds(1000.0 / FpsNumerator), DispatcherPriority.Render, CaptureTick);
            _timer.Start();
            _running = true;

            Log.Information("NDI output started as '{Source}' ({W}×{H} @ {Fps}fps, scale {Scale:0.##}×) on {Os}, {Version}",
                SourceName, Width, Height, FpsNumerator, _captureScale, RuntimeInformation.OSDescription, NdiVersion());
        }
        catch (Exception ex)
        {
            UnavailableReason = ex.Message;
            IsAvailable = false;
            Log.Error(ex, "Failed to start NDI output");
            Stop();
        }
    }

    public void Stop()
    {
        if (_running)
            Log.Information("NDI output '{Source}' stopping after {Painted} painted frames", SourceName, _paintGate.PaintCount);
        _running = false;
        _timer?.Stop();
        _timer = null;
        if (_programFeed is not null)
            _programFeed.PropertyChanged -= OnProgramFeedChanged;
        _programFeed = null;
        _paintGate = new NdiPaintGate();
        _captureWindow?.Close();
        _captureWindow = null;
        _captureRoot = null;
        _captureBitmap?.Dispose();
        _captureBitmap = null;
        _captureBuffer = null;
        _clipSender?.Dispose();
        _clipSender = null;
        _lastClipFrame = null;
        _videoFrame?.Dispose();
        _videoFrame = null;
        lock (_audioLock)
        {
            _sender?.Dispose();
            _sender = null;
        }
        ReleaseNdi();
    }

    public void Dispose() => Stop();

    private void OnProgramFeedChanged(object? sender, PropertyChangedEventArgs e)
    {
        _paintGate.NoteChanged();
        if (e.PropertyName == nameof(ProjectorViewModel.AnnouncementImage))
            SendClipFrame();
        if (_keepsAlpha == true)
            _checkForEmptyFrame = true;
    }

    public void SendAudio(MediaAudioBlock block)
    {
        lock (_audioLock)
        {
            if (!_running || _sender is null) return;
            var handle = GCHandle.Alloc(block.Samples, GCHandleType.Pinned);
            try
            {
                var frame = new NDIlib.audio_frame_v2_t
                {
                    sample_rate = block.SampleRate,
                    no_channels = block.Channels,
                    no_samples = block.Frames,
                    channel_stride_in_bytes = block.Stride * sizeof(float),
                    timecode = NDIlib.send_timecode_synthesize,
                    p_data = handle.AddrOfPinnedObject(),
                };
                _sender.Send(ref frame);
                Interlocked.Add(ref _audioFrames, block.Frames);
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "NDI clip sound failed");
            }
            finally
            {
                handle.Free();
            }
        }
    }

    /// <summary>True when a clip fills the screen and its frames go straight out, so the view needs no drawing.</summary>
    private bool SendClipFrame()
    {
        if (_programFeed?.FullScreenClipFrame is not { } frame || _clipSender is null)
        {
            _lastClipFrame = null;
            return false;
        }

        if (!ReferenceEquals(frame, _lastClipFrame))
        {
            _lastClipFrame = frame;
            _clipSender.Submit(frame);
        }
        return true;
    }

    private void CaptureTick(object? sender, EventArgs e)
    {
        if (!_running || _captureRoot is null || _captureBitmap is null || _captureBuffer is null || _videoFrame is null || _sender is null)
            return;

        var nowMs = _clock.Elapsed.TotalMilliseconds;
        WatchTickGap(nowMs);
        WatchReceivers();
        WatchAlpha();
        if (nowMs - _lastReportMs >= HealthReportMs)
            ReportHealth(nowMs);

        if (SendClipFrame())
            return;

        if (!_paintGate.ShouldPaint(NdiCaptureWindowChrome.SkipUnchanged, motionLive: false))
        {
            _health.RecordSkip();
            return;
        }

        var paintStartMs = _clock.Elapsed.TotalMilliseconds;
        try
        {
            _captureWindow?.UpdateLayout();
            _captureBitmap.Render(_captureRoot);

            const int stride = Width * 4;
            var handle = GCHandle.Alloc(_captureBuffer, GCHandleType.Pinned);
            try
            {
                _captureBitmap.CopyPixels(
                    new PixelRect(0, 0, Width, Height),
                    handle.AddrOfPinnedObject(),
                    _captureBuffer.Length,
                    stride);

                if (_checkForEmptyFrame)
                    WarnIfTextIsMissing(_captureBuffer, stride);

                NdiPixelConvert.ToStraightBgra(_captureBuffer, Width, Height, stride, _captureIsRgba,
                    keepAlpha: _programFeed?.KeepsNdiAlpha == true);

                CopyRows(_captureBuffer, stride, _videoFrame.BufferPtr, _videoFrame.Stride, Height);
            }
            finally
            {
                handle.Free();
            }

            _clipSender!.SendInstead(_videoFrame);
            _paintGate.MarkPainted();
            _health.RecordPaint(_clock.Elapsed.TotalMilliseconds - paintStartMs);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "NDI frame capture failed");
        }
    }

    private void WatchTickGap(double nowMs)
    {
        if (_lastTickMs >= 0)
        {
            var gapMs = nowMs - _lastTickMs;
            _health.RecordTickGap(gapMs);
            if (NdiHealthStats.IsStall(gapMs))
                Log.Warning("NDI capture held up {Gap:0} ms: the app's UI thread was busy (screens freeze for that long)", gapMs);
        }
        _lastTickMs = nowMs;
    }

    private void WatchReceivers()
    {
        var receivers = _sender!.Connections;
        var onProgram = receivers > 0 && _sender.Tally.on_program;
        if (receivers == _receivers && onProgram == _onProgram)
            return;

        if (_receivers < 0)
            Log.Information("NDI receivers: {After}", receivers);
        else if (receivers != _receivers)
            Log.Information("NDI receivers {Before} → {After}", _receivers, receivers);
        if (onProgram != _onProgram)
            Log.Information(onProgram ? "NDI '{Source}' is on program in the receiver" : "NDI '{Source}' left program", SourceName);
        _receivers = receivers;
        _onProgram = onProgram;
    }

    private void WatchAlpha()
    {
        var keepsAlpha = _programFeed?.KeepsNdiAlpha == true;
        if (keepsAlpha == _keepsAlpha)
            return;

        Log.Information(keepsAlpha
            ? "NDI sending transparent background (alpha kept)"
            : "NDI sending solid frames (alpha forced opaque)");
        _keepsAlpha = keepsAlpha;
        _checkForEmptyFrame = keepsAlpha;
    }

    /// <summary>A transparent frame with no pixels looks the same in OBS as no source at all, so say so in the log.</summary>
    private void WarnIfTextIsMissing(byte[] pixels, int stride)
    {
        _checkForEmptyFrame = false;
        if (_programFeed is not { ShowSlide: true, BodyRegion: { Visible: true, DisplayText.Length: > 0 } } feed)
            return;

        for (var y = 0; y < Height; y += 4)
        {
            for (var x = 0; x < Width; x += 4)
            {
                if (pixels[y * stride + x * 4 + 3] > 0) return;
            }
        }

        Log.Warning("NDI frame is empty although the slide has {Chars} characters of text", feed.BodyRegion.DisplayText.Length);
    }

    private void ReportHealth(double nowMs)
    {
        var w = _health.TakeWindow();
        _lastReportMs = nowMs;
        Log.Information(
            "NDI health: {Receivers} receiver(s), on program {OnProgram}, {Painted} painted / {Skipped} skipped, " +
            "{Clip} clip frames, {Audio} sound samples, " +
            "paint avg {Avg:0.0} ms max {Max:0.0} ms ({Slow} over budget), longest tick gap {Gap:0} ms, alpha {Alpha}",
            Math.Max(_receivers, 0), _onProgram ? "yes" : "no", w.Painted, w.Skipped,
            _clipSender?.TakeSentCount() ?? 0, Interlocked.Exchange(ref _audioFrames, 0),
            w.AveragePaintMs, w.MaxPaintMs, w.SlowPaints, w.LongestTickGapMs, _keepsAlpha == true ? "kept" : "opaque");
    }

    private static string NdiVersion()
    {
        try
        {
            return Marshal.PtrToStringAnsi(NDIlib.version()) ?? "NDI version unknown";
        }
        catch (Exception ex)
        {
            Log.Debug(ex, "NDI version unavailable");
            return "NDI version unknown";
        }
    }

    private static void CopyRows(byte[] src, int srcStride, IntPtr dest, int destStride, int rows)
    {
        var rowBytes = Math.Min(srcStride, destStride);
        for (var y = 0; y < rows; y++)
            Marshal.Copy(src, y * srcStride, dest + y * destStride, rowBytes);
    }

    private void ProbeAvailability()
    {
        try
        {
            if (EnsureNdiInitialized())
            {
                IsAvailable = true;
                UnavailableReason = null;
                ReleaseNdi();
            }
        }
        catch (DllNotFoundException ex)
        {
            IsAvailable = false;
            UnavailableReason =
                "NDI runtime not found. Install NDI Tools or the NDI SDK (libndi.dylib / Processing.NDI.Lib.x64.dll).";
            Log.Debug(ex, "NDI runtime missing");
        }
        catch (Exception ex)
        {
            IsAvailable = false;
            UnavailableReason = ex.Message;
            Log.Debug(ex, "NDI probe failed");
        }
    }

    private static bool EnsureNdiInitialized()
    {
        lock (InitLock)
        {
            if (_ndiInitialized)
            {
                _ndiRefCount++;
                return true;
            }

            MapWindowsNdiLibrary();
            MapMacNdiLibrary();

            if (!NDIlib.initialize())
            {
                throw new InvalidOperationException("NDIlib.initialize() returned false.");
            }

            _ndiInitialized = true;
            _ndiRefCount = 1;
            return true;
        }
    }

    private static void ReleaseNdi()
    {
        lock (InitLock)
        {
            if (!_ndiInitialized || _ndiRefCount <= 0) return;
            _ndiRefCount--;
            if (_ndiRefCount > 0) return;
            NDIlib.destroy();
            _ndiInitialized = false;
        }
    }

    /// <summary>
    /// Installed Macs don't carry their own NDI library, so point the wrapper at the one NDI Tools installed.
    /// The wrapper already owns the assembly's import resolver; this event is asked only when that finds nothing.
    /// </summary>
    private static void MapMacNdiLibrary()
    {
        if (_macRuntimePrepared || !OperatingSystem.IsMacOS())
            return;

        _macRuntimePrepared = true;
        AssemblyLoadContext.Default.ResolvingUnmanagedDll += (_, name) =>
        {
            if (name != "NDILib") return IntPtr.Zero;

            var path = NdiRuntimeLocator.FindMacLibrary(NdiRuntimeLocator.MacLibraryPaths);
            if (path is null || !NativeLibrary.TryLoad(path, out var handle)) return IntPtr.Zero;

            Log.Information("NDI Mac runtime loaded from {Path}", path);
            return handle;
        };
    }

    private static void MapWindowsNdiLibrary()
    {
        if (_windowsRuntimePrepared || !OperatingSystem.IsWindows())
            return;

        _windowsRuntimePrepared = true;

        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        var path = NdiRuntimeLocator.FindWindowsLibrary(
            Environment.GetEnvironmentVariable("NDI_RUNTIME_DIR_V6"),
            Environment.GetEnvironmentVariable("NDI_RUNTIME_DIR_V5"),
            Path.Combine(programFiles, "NDI", "NDI 6 Runtime", "v6"),
            Path.Combine(programFiles, "NDI", "NDI 6 Tools", "Runtime"),
            Path.Combine(programFiles, "NDI", "NDI 5 Runtime", "v5"),
            Path.Combine(programFiles, "NDI", "NDI 5 Tools", "Runtime"),
            AppContext.BaseDirectory);

        if (path is null)
            return;

        Environment.SetEnvironmentVariable(
            "PATH",
            NdiRuntimeLocator.WithLibraryDirectoryFirst(Environment.GetEnvironmentVariable("PATH"), path));

        if (NativeLibrary.TryLoad(path, out _))
            Log.Information("NDI Windows runtime mapped from {Path}", path);
        else
            Log.Warning("NDI Windows runtime found at {Path} but failed to load", path);
    }
}
