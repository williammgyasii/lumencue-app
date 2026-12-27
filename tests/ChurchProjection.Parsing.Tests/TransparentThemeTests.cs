using ChurchProjection.Core.Models.Theme;
using ChurchProjection.UI.Services;
using Xunit;

namespace ChurchProjection.Parsing.Tests;

public class TransparentThemeTests
{
    [Fact]
    public void Transparent_theme_paints_nothing_even_with_a_live_background_selected()
    {
        Assert.Equal(ThemeBackgroundPaint.None,
            ThemeBackgroundResolve.Choose(ThemeBackgroundKind.Transparent, hasLiveFrame: true, hasThemeImage: true));
        Assert.Equal(ThemeBackgroundPaint.None,
            ThemeBackgroundResolve.Choose(ThemeBackgroundKind.Transparent, hasLiveFrame: false, hasThemeImage: false));
    }

    [Fact]
    public void Transparent_theme_does_not_take_live_background_selection()
    {
        Assert.False(ThemeBackgroundResolve.AcceptsLiveSelection(ThemeBackgroundKind.Transparent));
    }

    [Theory]
    [InlineData(ThemeBackgroundKind.Transparent, true)]
    [InlineData(ThemeBackgroundKind.Solid, false)]
    [InlineData(ThemeBackgroundKind.Image, false)]
    [InlineData(ThemeBackgroundKind.Placeholder, false)]
    [InlineData(ThemeBackgroundKind.KeyColorGreen, false)]
    public void Only_a_transparent_theme_keeps_alpha_on_ndi(ThemeBackgroundKind kind, bool keeps)
    {
        Assert.Equal(keeps, ThemeBackgroundResolve.KeepsAlpha(kind));
    }

    [Fact]
    public void Transparent_theme_background_colour_is_fully_clear()
    {
        var theme = new Theme { BackgroundKind = ThemeBackgroundKind.Transparent, BackgroundColor = "#FF112233" };
        Assert.Equal("#00000000", theme.EffectiveBackgroundColor);
    }

    [Theory]
    [InlineData(ThemeBackgroundKind.Solid, "Solid colour")]
    [InlineData(ThemeBackgroundKind.Image, "Image")]
    [InlineData(ThemeBackgroundKind.Placeholder, "Motion / video")]
    [InlineData(ThemeBackgroundKind.Transparent, "Transparent")]
    public void Studio_labels_each_background_type(ThemeBackgroundKind kind, string label)
    {
        Assert.Equal(label, ThemeBackgroundStudio.Label(kind));
    }

    [Fact]
    public void Transparent_theme_hides_colour_and_image_pickers()
    {
        Assert.False(ThemeBackgroundStudio.ShowsColorPicker(ThemeBackgroundKind.Transparent));
        Assert.False(ThemeBackgroundStudio.ShowsImagePicker(ThemeBackgroundKind.Transparent));
    }

    [Fact]
    public void Keeping_alpha_leaves_a_clear_pixel_clear()
    {
        var pixels = new byte[] { 0, 0, 0, 0 };

        NdiPixelConvert.ToStraightBgra(pixels, 1, 1, 4, sourceIsRgba: true, keepAlpha: true);

        Assert.Equal(new byte[] { 0, 0, 0, 0 }, pixels);
    }

    [Fact]
    public void Keeping_alpha_keeps_a_soft_edge_with_straight_colour()
    {
        // 50% white text edge, premultiplied RGBA.
        var pixels = new byte[] { 128, 128, 128, 128 };

        NdiPixelConvert.ToStraightBgra(pixels, 1, 1, 4, sourceIsRgba: true, keepAlpha: true);

        Assert.Equal(new byte[] { 255, 255, 255, 128 }, pixels);
    }

    [Fact]
    public void Keeping_alpha_leaves_a_solid_pixel_solid()
    {
        var pixels = new byte[] { 200, 120, 30, 255 };

        NdiPixelConvert.ToStraightBgra(pixels, 1, 1, 4, sourceIsRgba: true, keepAlpha: true);

        Assert.Equal(new byte[] { 30, 120, 200, 255 }, pixels);
    }

    [Fact]
    public void Without_keeping_alpha_a_clear_pixel_goes_out_as_solid_black()
    {
        var pixels = new byte[] { 0, 0, 0, 0 };

        NdiPixelConvert.ToStraightBgra(pixels, 1, 1, 4, sourceIsRgba: true, keepAlpha: false);

        Assert.Equal(new byte[] { 0, 0, 0, 255 }, pixels);
    }
}
