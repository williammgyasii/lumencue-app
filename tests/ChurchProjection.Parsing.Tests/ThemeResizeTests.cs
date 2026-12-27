using ChurchProjection.Core.Models.Theme;
using Xunit;

namespace ChurchProjection.Parsing.Tests;

public class ThemeResizeTests
{
    private const double Tol = 0.5;

    // A 400x200 box at (100, 100): right edge 500, bottom 300, centre (300, 200), ratio 2.
    private static ThemeRect Box => new(100, 100, 400, 200);

    [Fact]
    public void When_the_right_handle_is_dragged_then_only_the_right_edge_moves()
    {
        var r = ThemeResize.Apply(Box, "r", 50, 0, keepRatio: false, fromCenter: false, ratio: 2);

        Assert.Equal(new ThemeRect(100, 100, 450, 200), r, RectComparer.Instance);
    }

    [Fact]
    public void When_the_top_left_handle_is_dragged_then_the_bottom_right_corner_stays_put()
    {
        var r = ThemeResize.Apply(Box, "tl", -20, -10, keepRatio: false, fromCenter: false, ratio: 2);

        Assert.Equal(new ThemeRect(80, 90, 420, 210), r, RectComparer.Instance);
    }

    [Fact]
    public void When_shift_is_held_on_a_corner_then_the_box_keeps_its_proportions()
    {
        var r = ThemeResize.Apply(Box, "br", 100, 10, keepRatio: true, fromCenter: false, ratio: 2);

        Assert.Equal(new ThemeRect(100, 100, 500, 250), r, RectComparer.Instance);
    }

    [Fact]
    public void When_shift_is_held_on_the_top_left_corner_then_the_bottom_right_corner_stays_put()
    {
        var r = ThemeResize.Apply(Box, "tl", -100, 0, keepRatio: true, fromCenter: false, ratio: 2);

        Assert.Equal(new ThemeRect(0, 50, 500, 250), r, RectComparer.Instance);
    }

    [Fact]
    public void When_option_is_held_then_both_sides_grow_equally_around_the_centre()
    {
        var r = ThemeResize.Apply(Box, "r", 50, 0, keepRatio: false, fromCenter: true, ratio: 2);

        Assert.Equal(new ThemeRect(50, 100, 500, 200), r, RectComparer.Instance);
    }

    [Fact]
    public void When_shift_and_option_are_held_on_a_corner_then_it_grows_evenly_from_the_centre_in_proportion()
    {
        var r = ThemeResize.Apply(Box, "br", 50, 0, keepRatio: true, fromCenter: true, ratio: 2);

        // Width grows by 2×50 = 500, height follows at 250; the centre stays at (300, 200).
        Assert.Equal(new ThemeRect(50, 75, 500, 250), r, RectComparer.Instance);
    }

    [Fact]
    public void When_a_box_is_shrunk_past_the_minimum_then_it_stops_at_20_and_its_far_edge_stays_put()
    {
        var r = ThemeResize.Apply(Box, "l", 500, 0, keepRatio: false, fromCenter: false, ratio: 2);

        Assert.Equal(new ThemeRect(480, 100, 20, 200), r, RectComparer.Instance);
    }

    private sealed class RectComparer : IEqualityComparer<ThemeRect>
    {
        public static readonly RectComparer Instance = new();
        public bool Equals(ThemeRect a, ThemeRect b) =>
            Math.Abs(a.X - b.X) < Tol && Math.Abs(a.Y - b.Y) < Tol
            && Math.Abs(a.Width - b.Width) < Tol && Math.Abs(a.Height - b.Height) < Tol;
        public int GetHashCode(ThemeRect r) => 0;
    }
}
