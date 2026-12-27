using ChurchProjection.Core.Models.Content;
using ChurchProjection.Core.Services;
using Xunit;

namespace ChurchProjection.Parsing.Tests;

public class SongSlideEditTests
{
    private static List<SongSection> Song(out SongSection verse, out SongSection chorus, out SongSection bridge)
    {
        verse = new SongSection { SectionType = "verse", SectionOrder = 1, Text = "v1" };
        chorus = new SongSection { SectionType = "chorus", SectionOrder = 2, Text = "c" };
        bridge = new SongSection { SectionType = "bridge", SectionOrder = 3, Text = "b" };
        return [verse, chorus, bridge];
    }

    [Fact]
    public void Duplicate_PutsACopyRightAfterTheOriginal()
    {
        var sections = Song(out var verse, out var chorus, out var bridge);

        var copy = SongSlideEdit.Duplicate(sections, chorus);

        Assert.Equal([verse, chorus, copy, bridge], sections);
        Assert.NotSame(chorus, copy);
        Assert.Equal("chorus", copy.SectionType);
        Assert.Equal("c", copy.Text);
        Assert.Equal(0, copy.Id);
    }

    [Fact]
    public void Duplicate_ResequencesTheOrder()
    {
        var sections = Song(out _, out var chorus, out _);

        SongSlideEdit.Duplicate(sections, chorus);

        Assert.Equal([1, 2, 3, 4], sections.Select(s => s.SectionOrder));
    }

    [Fact]
    public void Duplicate_TheLastSection_AppendsTheCopy()
    {
        var sections = Song(out _, out _, out var bridge);

        var copy = SongSlideEdit.Duplicate(sections, bridge);

        Assert.Same(copy, sections[^1]);
        Assert.Equal("b", copy.Text);
    }

    [Fact]
    public void Remove_TakesTheSectionOutAndResequences()
    {
        var sections = Song(out var verse, out var chorus, out var bridge);

        var removed = SongSlideEdit.Remove(sections, chorus);

        Assert.True(removed);
        Assert.Equal([verse, bridge], sections);
        Assert.Equal([1, 2], sections.Select(s => s.SectionOrder));
    }

    [Fact]
    public void Remove_TheOnlySection_IsRefusedSoTheSongIsNeverEmpty()
    {
        var only = new SongSection { SectionType = "verse", SectionOrder = 1, Text = "v1" };
        var sections = new List<SongSection> { only };

        var removed = SongSlideEdit.Remove(sections, only);

        Assert.False(removed);
        Assert.Equal([only], sections);
    }

    [Fact]
    public void Remove_ASectionNotInTheSong_ChangesNothing()
    {
        var sections = Song(out _, out _, out _);
        var stranger = new SongSection { SectionType = "tag", Text = "t" };

        var removed = SongSlideEdit.Remove(sections, stranger);

        Assert.False(removed);
        Assert.Equal(3, sections.Count);
    }
}
