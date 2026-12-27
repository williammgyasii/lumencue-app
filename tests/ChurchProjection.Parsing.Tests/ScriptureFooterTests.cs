using ChurchProjection.Core.Models.Slides;
using Xunit;

namespace ChurchProjection.Parsing.Tests;

public class ScriptureFooterTests
{
    [Theory]
    [InlineData("Isaiah 62:6 (KJV)", "KJV")]
    [InlineData("Isaiah 62:6 (AMPC)", "AMPC")]
    [InlineData("KJV", "KJV")]
    [InlineData("", null)]
    public void When_a_verse_is_live_then_its_footer_names_the_translation(string footer, string? translation)
    {
        Assert.Equal(translation, ScriptureFooter.Translation(footer));
    }
}
