namespace ChurchProjection.Core.Models.Theme;

public readonly record struct ThemeRect(double X, double Y, double Width, double Height);

/// <summary>
/// Resizing a Theme Studio box from one of its handles ("tl","t","tr","l","r","bl","b","br").
/// Shift (<c>keepRatio</c>) keeps a corner drag in proportion; Option (<c>fromCenter</c>) grows both
/// sides equally around the centre.
/// </summary>
public static class ThemeResize
{
    public const double MinSize = 20;

    public static ThemeRect Apply(
        ThemeRect box, string handle, double dx, double dy,
        bool keepRatio, bool fromCenter, double ratio)
    {
        bool left = handle.Contains('l'), right = handle.Contains('r');
        bool top = handle.Contains('t'), bottom = handle.Contains('b');
        var grow = fromCenter ? 2 : 1;

        var w = box.Width + grow * (right ? dx : left ? -dx : 0);
        var h = box.Height + grow * (bottom ? dy : top ? -dy : 0);

        if (keepRatio && ratio > 0 && (left || right) && (top || bottom))
        {
            if (Math.Abs(w / box.Width - 1) >= Math.Abs(h / box.Height - 1)) h = w / ratio;
            else w = h * ratio;
        }

        w = Math.Max(MinSize, w);
        h = Math.Max(MinSize, h);

        var x = fromCenter ? box.X + (box.Width - w) / 2 : left ? box.X + box.Width - w : box.X;
        var y = fromCenter ? box.Y + (box.Height - h) / 2 : top ? box.Y + box.Height - h : box.Y;
        return new ThemeRect(x, y, w, h);
    }
}
