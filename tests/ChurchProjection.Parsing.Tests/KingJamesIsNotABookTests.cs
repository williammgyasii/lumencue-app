using ChurchProjection.Core.Parsing;
using Xunit;

namespace ChurchProjection.Parsing.Tests;

public class KingJamesIsNotABookTests
{
    [Theory]
    [InlineData("Uh, so go, go-- you use the King James first. In the King James, it says,")]
    [InlineData("Go to the King James first, then we'll come to the NIV.")]
    [InlineData("read it in the New King James")]
    [InlineData("the King James Version says")]
    [InlineData("you use the King James")]
    public void TranslationName_IsNeverReadAsTheBookOfJames(string spoken)
    {
        Assert.DoesNotContain(ScriptureReferenceParser.ExtractFromSpoken(spoken), r => r.Book == "James");
        Assert.DoesNotContain(ScriptureReferenceParser.ExtractAll(spoken), r => r.Book == "James");
    }

    [Theory]
    [InlineData("turn to James chapter one verse five", 1)]
    [InlineData("King James says it in James 2", 2)]
    public void TheBookOfJames_IsStillFound(string spoken, int chapter)
    {
        var refs = ScriptureReferenceParser.ExtractFromSpoken(spoken)
            .Concat(ScriptureReferenceParser.ExtractAll(spoken));

        Assert.Contains(refs, r => r.Book == "James" && r.Chapter == chapter);
    }
}
