using ChurchProjection.Core.Models.Theme;
using Xunit;

namespace ChurchProjection.Parsing.Tests;

public class ThemeSnapTests
{
    private const double CanvasW = 1920;
    private const double CanvasH = 1080;
    private const double Threshold = 12;
    private const double Tol = 0.5;

    [Fact]
    public void When_a_box_is_dragged_near_the_middle_then_it_snaps_to_the_centre_and_shows_both_guides()
    {
        // 600x200 box: centred is (660, 440).
        var snap = ThemeSnap.Snap(668, 433, 600, 200, CanvasW, CanvasH, Threshold);

        Assert.Equal(660, snap.X, Tol);
        Assert.Equal(440, snap.Y, Tol);
        Assert.Equal(960, snap.GuideX);
        Assert.Equal(540, snap.GuideY);
    }

    [Fact]
    public void When_a_box_is_far_from_every_line_then_it_stays_where_the_pointer_put_it()
    {
        var snap = ThemeSnap.Snap(300, 250, 600, 200, CanvasW, CanvasH, Threshold);

        Assert.Equal(300, snap.X, Tol);
        Assert.Equal(250, snap.Y, Tol);
        Assert.Null(snap.GuideX);
        Assert.Null(snap.GuideY);
    }

    [Fact]
    public void When_a_box_nears_the_left_and_bottom_edges_then_it_snaps_flush_to_them()
    {
        var snap = ThemeSnap.Snap(7, 875, 600, 200, CanvasW, CanvasH, Threshold);

        Assert.Equal(0, snap.X, Tol);
        Assert.Equal(880, snap.Y, Tol);
        Assert.Equal(0, snap.GuideX);
        Assert.Equal(1080, snap.GuideY);
    }

    [Fact]
    public void When_a_box_nears_the_right_edge_then_its_right_side_snaps_to_the_edge()
    {
        var snap = ThemeSnap.Snap(1315, 250, 600, 200, CanvasW, CanvasH, Threshold);

        Assert.Equal(1320, snap.X, Tol);
        Assert.Equal(1920, snap.GuideX);
    }

    [Fact]
    public void When_only_one_axis_is_near_a_line_then_only_that_axis_snaps()
    {
        var snap = ThemeSnap.Snap(655, 250, 600, 200, CanvasW, CanvasH, Threshold);

        Assert.Equal(660, snap.X, Tol);
        Assert.Equal(250, snap.Y, Tol);
        Assert.Equal(960, snap.GuideX);
        Assert.Null(snap.GuideY);
    }

    [Fact]
    public void When_the_pointer_pulls_past_the_threshold_then_the_box_comes_off_the_line()
    {
        var snap = ThemeSnap.Snap(660 + Threshold + 1, 250, 600, 200, CanvasW, CanvasH, Threshold);

        Assert.Equal(660 + Threshold + 1, snap.X, Tol);
        Assert.Null(snap.GuideX);
    }
}
