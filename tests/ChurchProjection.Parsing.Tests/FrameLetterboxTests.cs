using ChurchProjection.Core.Services;
using Xunit;

namespace ChurchProjection.Parsing.Tests;

public class FrameLetterboxTests
{
    [Theory]
    [InlineData(1920, 1080, 0, 0, 1920, 1080)]
    [InlineData(1280, 720, 0, 0, 1920, 1080)]
    [InlineData(1920, 960, 0, 60, 1920, 960)]
    [InlineData(608, 1080, 656, 0, 608, 1080)]
    public void A_clip_is_centred_and_never_cropped(int w, int h, int x, int y, int fitW, int fitH) =>
        Assert.Equal(new FrameLetterbox.Placement(x, y, fitW, fitH), FrameLetterbox.Fit(w, h, 1920, 1080));

    [Fact]
    public void A_wide_clip_keeps_its_pixels_and_gets_black_bars_over_whatever_was_there()
    {
        var src = Enumerable.Range(0, 4 * 2 * 4).Select(i => (byte)(i + 1)).ToArray();
        var dest = Enumerable.Repeat((byte)99, 4 * 4 * 4).ToArray();

        FrameLetterbox.Draw(src, 4, 2, dest, 4, 4);

        Assert.All(dest[..16], b => Assert.Equal(0, b));
        Assert.Equal(src, dest[16..48]);
        Assert.All(dest[48..], b => Assert.Equal(0, b));
    }

    [Fact]
    public void A_smaller_clip_is_scaled_smoothly_and_keeps_its_edge_colours()
    {
        byte[] src = [0, 0, 0, 255, 200, 200, 200, 255];
        var dest = new byte[4 * 2 * 4];

        FrameLetterbox.Draw(src, 2, 1, dest, 4, 2);

        var row = new[] { dest[0], dest[4], dest[8], dest[12] };
        Assert.Equal((0, 200), (row[0], row[3]));
        Assert.True(row[0] < row[1] && row[1] < row[2] && row[2] < row[3]);
    }
}
