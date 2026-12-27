using ChurchProjection.Core.Bible;
using Xunit;

namespace ChurchProjection.Parsing.Tests;

public class BiblePickerShortlistTests
{
    private static readonly string[] Available =
        ["KJV", "BSB", "WEB", "NET", "ASV", "TLB", "AMPC", "ESV", "NIV", "NLT", "MSG", "AMP"];

    [Fact]
    public void Shows_only_the_pastors_translations_in_the_order_given()
    {
        var picker = BiblePickerShortlist.Apply(Available, "KJV,NET,NLT,MSG,AMP,TLB");

        Assert.Equal(["KJV", "NET", "NLT", "MSG", "AMP", "TLB"], picker);
    }

    [Fact]
    public void Skips_a_listed_translation_this_machine_does_not_have()
    {
        var picker = BiblePickerShortlist.Apply(Available, "kjv, NKJV ,net");

        Assert.Equal(["KJV", "NET"], picker);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("NKJV,CSB")]
    public void No_usable_shortlist_shows_everything(string? saved)
    {
        Assert.Equal(Available, BiblePickerShortlist.Apply(Available, saved));
    }
}
