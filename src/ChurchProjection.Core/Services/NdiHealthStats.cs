namespace ChurchProjection.Core.Services;

/// <summary>
/// Counts what the NDI sender did since the last health report: frames painted and skipped,
/// how long each paint took, and the longest gap between capture ticks. Capture runs on the
/// UI thread, so a long gap means the whole app was frozen for that long.
/// </summary>
public sealed class NdiHealthStats
{
    /// <summary>One frame at 15 fps.</summary>
    public const double FrameBudgetMs = 1000.0 / 15;

    /// <summary>A gap this long between ticks is a freeze an operator would notice.</summary>
    public const double StallMs = 500;

    private int _painted;
    private int _skipped;
    private int _slowPaints;
    private double _totalPaintMs;
    private double _maxPaintMs;
    private double _longestGapMs;

    public void RecordPaint(double ms)
    {
        _painted++;
        _totalPaintMs += ms;
        _maxPaintMs = Math.Max(_maxPaintMs, ms);
        if (ms > FrameBudgetMs) _slowPaints++;
    }

    public void RecordSkip() => _skipped++;

    public void RecordTickGap(double ms) => _longestGapMs = Math.Max(_longestGapMs, ms);

    public static bool IsStall(double gapMs) => gapMs >= StallMs;

    public NdiHealthWindow TakeWindow()
    {
        var window = new NdiHealthWindow(
            _painted,
            _skipped,
            _slowPaints,
            _painted == 0 ? 0 : _totalPaintMs / _painted,
            _maxPaintMs,
            _longestGapMs);
        _painted = _skipped = _slowPaints = 0;
        _totalPaintMs = _maxPaintMs = _longestGapMs = 0;
        return window;
    }
}

public readonly record struct NdiHealthWindow(
    int Painted,
    int Skipped,
    int SlowPaints,
    double AveragePaintMs,
    double MaxPaintMs,
    double LongestTickGapMs);
