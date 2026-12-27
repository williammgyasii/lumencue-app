namespace ChurchProjection.Core.Models.Theme;

/// <summary>Where a dragged box lands when Shift is held, and which guide lines to draw.</summary>
public readonly record struct SnapResult(double X, double Y, double? GuideX, double? GuideY);

/// <summary>
/// Shift-drag snapping in Theme Studio: a box within <c>threshold</c> design px of the canvas's
/// left edge, centre line or right edge (and top, middle, bottom) clicks onto it.
/// </summary>
public static class ThemeSnap
{
    public static SnapResult Snap(
        double x, double y, double width, double height,
        double canvasWidth, double canvasHeight, double threshold)
    {
        var (sx, gx) = SnapAxis(x, width, canvasWidth, threshold);
        var (sy, gy) = SnapAxis(y, height, canvasHeight, threshold);
        return new SnapResult(sx, sy, gx, gy);
    }

    private static (double Position, double? Guide) SnapAxis(double start, double size, double canvas, double threshold)
    {
        (double Position, double Guide)[] lines =
        [
            (0, 0),
            ((canvas - size) / 2, canvas / 2),
            (canvas - size, canvas),
        ];

        var best = lines.MinBy(l => Math.Abs(start - l.Position));
        return Math.Abs(start - best.Position) <= threshold ? (best.Position, best.Guide) : (start, null);
    }
}
