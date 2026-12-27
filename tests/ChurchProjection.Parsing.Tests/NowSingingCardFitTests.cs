using ChurchProjection.Core.Services;
using Xunit;

namespace ChurchProjection.Parsing.Tests;

public class NowSingingCardFitTests
{
    private const double Base = 206;
    private const double Margin = OperatorWorkspaceChrome.ScriptureCardMarginX;

    private static double RowWidth(double pane, double slider)
    {
        var scale = OperatorWorkspaceChrome.NowSingingFitScale(pane, slider, Base);
        var columns = OperatorWorkspaceChrome.NowSingingColumns(pane, slider, Base);
        return columns * (Base * scale + Margin);
    }

    [Theory]
    [InlineData(590, 1.0)]   // today's screen: three cards and a gap on the right
    [InlineData(900, 1.0)]
    [InlineData(590, 1.6)]   // the size slider turned up
    public void When_the_pane_is_wider_than_the_cards_then_they_stretch_to_fill_the_row(double pane, double slider)
    {
        var inner = pane - OperatorWorkspaceChrome.ScriptureListPaddingX - OperatorWorkspaceChrome.ScriptureRowSlack;

        Assert.InRange(RowWidth(pane, slider), inner - 2, inner);
    }

    [Fact]
    public void When_the_slider_is_turned_up_then_fewer_bigger_cards_fit_a_row()
    {
        Assert.Equal(3, OperatorWorkspaceChrome.NowSingingColumns(700, 1.0, Base));
        Assert.Equal(2, OperatorWorkspaceChrome.NowSingingColumns(700, 1.2, Base));
        Assert.True(OperatorWorkspaceChrome.NowSingingFitScale(700, 1.2, Base)
                    > OperatorWorkspaceChrome.NowSingingFitScale(700, 1.0, Base));
    }

    [Fact]
    public void When_the_pane_is_narrower_than_one_card_then_one_card_fills_it()
    {
        Assert.Equal(1, OperatorWorkspaceChrome.NowSingingColumns(150, 1.0, Base));
    }

    [Fact]
    public void When_the_pane_width_is_not_known_yet_then_the_slider_size_is_used()
    {
        Assert.Equal(1.3, OperatorWorkspaceChrome.NowSingingFitScale(0, 1.3, Base));
    }
}
