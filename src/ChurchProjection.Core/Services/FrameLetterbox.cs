namespace ChurchProjection.Core.Services;

/// <summary>
/// Fits a 32-bit frame inside a larger or smaller one without cropping, on black, the way the Media
/// layer draws it. A frame that already matches in width or height is copied, not resampled.
/// </summary>
public static class FrameLetterbox
{
    public readonly record struct Placement(int X, int Y, int Width, int Height);

    public static Placement Fit(int srcWidth, int srcHeight, int destWidth, int destHeight)
    {
        var scale = Math.Min((double)destWidth / srcWidth, (double)destHeight / srcHeight);
        var width = Math.Min(destWidth, (int)Math.Round(srcWidth * scale));
        var height = Math.Min(destHeight, (int)Math.Round(srcHeight * scale));
        return new Placement((destWidth - width) / 2, (destHeight - height) / 2, width, height);
    }

    public static void Draw(byte[] src, int srcWidth, int srcHeight, byte[] dest, int destWidth, int destHeight)
    {
        var at = Fit(srcWidth, srcHeight, destWidth, destHeight);
        var destStride = destWidth * 4;
        var sameSize = at.Width == srcWidth && at.Height == srcHeight;
        var columns = sameSize ? [] : Columns(srcWidth, at.Width);

        Parallel.For(0, destHeight, y =>
        {
            var row = dest.AsSpan(y * destStride, destStride);
            if (y < at.Y || y >= at.Y + at.Height)
            {
                row.Clear();
                return;
            }

            row[..(at.X * 4)].Clear();
            row[((at.X + at.Width) * 4)..].Clear();
            var picture = row.Slice(at.X * 4, at.Width * 4);
            if (sameSize)
                src.AsSpan((y - at.Y) * srcWidth * 4, srcWidth * 4).CopyTo(picture);
            else
                Resample(src, srcWidth, srcHeight, y - at.Y, at.Height, columns, picture);
        });
    }

    private static (int Left, int Weight)[] Columns(int srcWidth, int width)
    {
        var columns = new (int, int)[width];
        for (var x = 0; x < width; x++)
            columns[x] = Sample(x, width, srcWidth);
        return columns;
    }

    /// <summary>The source pixel to the left of (or above) an output pixel's centre, and how far past it in 1/256ths.</summary>
    private static (int Index, int Weight) Sample(int at, int size, int srcSize)
    {
        var pos = Math.Clamp((at + 0.5) * srcSize / size - 0.5, 0, srcSize - 1);
        var index = Math.Min((int)pos, Math.Max(0, srcSize - 2));
        return (index, (int)Math.Round((pos - index) * 256));
    }

    private static void Resample(byte[] src, int srcWidth, int srcHeight, int y, int height,
        (int Left, int Weight)[] columns, Span<byte> dest)
    {
        var (top, down) = Sample(y, height, srcHeight);
        var upper = src.AsSpan(top * srcWidth * 4, srcWidth * 4);
        var lower = srcHeight > 1 ? src.AsSpan((top + 1) * srcWidth * 4, srcWidth * 4) : upper;
        var next = srcWidth > 1 ? 4 : 0;

        for (var x = 0; x < columns.Length; x++)
        {
            var (left, across) = columns[x];
            var s = left * 4;
            var d = x * 4;
            for (var c = 0; c < 4; c++)
            {
                var a = upper[s + c] * (256 - across) + upper[s + next + c] * across;
                var b = lower[s + c] * (256 - across) + lower[s + next + c] * across;
                dest[d + c] = (byte)((a * (256 - down) + b * down + (1 << 15)) >> 16);
            }
        }
    }
}
