namespace ChurchProjection.Core.WordStudy;

/// <summary>Where a slide's text boxes go while the word strip covers the bottom of the 1920×1080 canvas.</summary>
public static class WordStripRoom
{
    /// <summary>Top edge of the word strip on the canvas.</summary>
    public const double StripTop = 800;

    public static (double Y, double Height) Fit(double y, double height)
    {
        if (y + height <= StripTop) return (y, height);
        if (y >= StripTop) return (StripTop - height, height);
        return (y, StripTop - y);
    }
}
