using System.Runtime.InteropServices;
using Avalonia.Media.Imaging;
using ChurchProjection.Core.Services;
using NewTek;
using NewTek.NDI;
using Serilog;

namespace ChurchProjection.UI.Services;

/// <summary>
/// Sends a full-screen clip's own frames to NDI on a background thread, skipping the program view.
/// Drawing that view for every frame costs the UI thread ~25 ms and tops out near 11 frames a second.
/// When a frame arrives before the last one has gone, only the newest is sent.
/// </summary>
internal sealed class NdiMediaFrameSender : IDisposable
{
    /// <summary>What the clip players pump, and what receivers are told to expect.</summary>
    private const int Fps = 30;

    private readonly Sender _sender;
    private readonly int _width;
    private readonly int _height;
    private readonly byte[] _canvas;
    private readonly VideoFrame _frame;
    private readonly Thread _thread;
    private readonly AutoResetEvent _wake = new(false);
    private readonly object _pendingLock = new();
    private readonly object _sendLock = new();

    private byte[] _pending = [];
    private byte[] _working = [];
    private int _pendingWidth;
    private int _pendingHeight;
    private bool _hasPending;
    private volatile bool _stopped;
    private int _sent;

    public NdiMediaFrameSender(Sender sender, int width, int height)
    {
        _sender = sender;
        _width = width;
        _height = height;
        _canvas = GC.AllocateArray<byte>(width * height * 4, pinned: true);
        // BGRX: a clip covers the whole screen, so receivers must ignore whatever is in its alpha bytes.
        _frame = new VideoFrame(Marshal.UnsafeAddrOfPinnedArrayElement(_canvas, 0), width, height, width * 4,
            NDIlib.FourCC_type_e.FourCC_type_BGRX, (float)width / height, Fps, 1,
            NDIlib.frame_format_type_e.frame_format_type_progressive);
        _thread = new Thread(Run) { IsBackground = true, Name = "LumenCue NDI video" };
        _thread.Start();
    }

    /// <summary>Frames sent since the last call.</summary>
    public int TakeSentCount() => Interlocked.Exchange(ref _sent, 0);

    /// <summary>Copies the frame and returns; call on the UI thread, which owns the bitmap.</summary>
    public void Submit(WriteableBitmap bitmap)
    {
        using var fb = bitmap.Lock();
        var (width, height) = (fb.Size.Width, fb.Size.Height);
        var stride = width * 4;
        lock (_pendingLock)
        {
            if (_pending.Length != stride * height)
                _pending = new byte[stride * height];
            if (fb.RowBytes == stride)
                Marshal.Copy(fb.Address, _pending, 0, _pending.Length);
            else
                for (var y = 0; y < height; y++)
                    Marshal.Copy(fb.Address + y * fb.RowBytes, _pending, y * stride, stride);
            (_pendingWidth, _pendingHeight, _hasPending) = (width, height, true);
        }
        _wake.Set();
    }

    /// <summary>Drops any clip frame still waiting, then sends this one, so an old clip frame can't land on top of it.</summary>
    public void SendInstead(VideoFrame composed)
    {
        lock (_sendLock)
        {
            lock (_pendingLock) _hasPending = false;
            _sender.Send(composed);
        }
    }

    private void Run()
    {
        while (true)
        {
            _wake.WaitOne();
            if (_stopped) return;
            try
            {
                lock (_sendLock)
                {
                    int width, height;
                    lock (_pendingLock)
                    {
                        if (!_hasPending) continue;
                        (_pending, _working) = (_working, _pending);
                        (width, height, _hasPending) = (_pendingWidth, _pendingHeight, false);
                    }
                    FrameLetterbox.Draw(_working, width, height, _canvas, _width, _height);
                    _sender.Send(_frame);
                }
                Interlocked.Increment(ref _sent);
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "NDI clip frame failed");
            }
        }
    }

    public void Dispose()
    {
        _stopped = true;
        _wake.Set();
        _thread.Join();
        _frame.Dispose();
        _wake.Dispose();
    }
}
