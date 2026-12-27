using ChurchProjection.Core.Parsing;
using Xunit;
using V = ChurchProjection.Core.Parsing.GroupedVerseMarkers.VerseText;

namespace ChurchProjection.Parsing.Tests;

public class GroupedVerseMarkersTests
{
    [Fact]
    public void Repair_SplitsLetteredMarkersOutOfTheVerseTheyWereGluedTo()
    {
        V[] chapter =
        [
            new(1, "Greetings. [2-5a] It is clear to us, friends. [5b-6] You paid careful attention."),
            new(7, "Do you know"), new(8, "Do you know"),
        ];

        var repaired = GroupedVerseMarkers.Repair(chapter);

        Assert.Equal(
            [
                new V(1, "Greetings."),
                new V(2, "It is clear to us, friends."),
                new V(3, "It is clear to us, friends."),
                new V(4, "It is clear to us, friends."),
                new V(5, "It is clear to us, friends."),
                new V(6, "You paid careful attention."),
                new V(7, "Do you know"),
                new V(8, "Do you know"),
            ],
            repaired);
    }

    [Fact]
    public void Repair_AGroupSharingGluedText_KeepsTheLeadingPartForEveryVerseInTheGroup()
    {
        V[] chapter = [new(3, "Lead text. [5] Five."), new(4, "Lead text. [5] Five.")];

        var repaired = GroupedVerseMarkers.Repair(chapter);

        Assert.Equal([new V(3, "Lead text."), new V(4, "Lead text."), new V(5, "Five.")], repaired);
    }

    [Fact]
    public void Repair_NeverOverwritesAVerseThatAlreadyHasItsOwnCleanRow()
    {
        V[] chapter = [new(1, "One. [2-3] Glued."), new(3, "Real three.")];

        var repaired = GroupedVerseMarkers.Repair(chapter);

        Assert.Equal([new V(1, "One."), new V(2, "Glued."), new V(3, "Real three.")], repaired);
    }

    [Fact]
    public void Repair_AChapterWithNoMarkers_IsUnchanged()
    {
        V[] chapter = [new(1, "In the beginning [the Word]."), new(2, "Two.")];

        Assert.Equal(chapter, GroupedVerseMarkers.Repair(chapter));
    }

    [Fact]
    public void HasMarkers_SeesLetteredSpansButNotBracketedWords()
    {
        Assert.True(GroupedVerseMarkers.HasMarkers("x [13b-14] y"));
        Assert.True(GroupedVerseMarkers.HasMarkers("x [7] y"));
        Assert.False(GroupedVerseMarkers.HasMarkers("He [the Lord] said [1 Kin 17:1]"));
    }

    [Theory]
    [InlineData("[2-5a]", 2, 5)]
    [InlineData("[5b-6]", 5, 6)]
    [InlineData("[13b]", 13, 13)]
    [InlineData("[1-3]", 1, 3)]
    public void Marker_ReadsTheVerseSpanIgnoringHalfVerseLetters(string marker, int start, int end)
    {
        var match = GroupedVerseMarkers.Marker.Match(marker);

        Assert.True(match.Success);
        Assert.Equal((start, end), GroupedVerseMarkers.Span(match));
    }
}
