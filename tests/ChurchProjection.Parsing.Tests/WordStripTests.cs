using ChurchProjection.Core.WordStudy;
using ChurchProjection.UI.Services;
using Xunit;

namespace ChurchProjection.Parsing.Tests;

public class WordStripTests
{
    private static readonly VerseWord Remembrancers = new(
        new OriginalWord("Isaiah", 62, 6, 13, "הַמַּזְכִּרִים", "hamazkirim", "O those [who] cause to remember", "H2142"),
        new LexiconEntry("H2142", "זָכַר", "zakhar", "to remember"));

    [Fact]
    public void When_a_word_is_picked_then_its_strip_shows_the_original_the_sound_the_English_and_the_root()
    {
        var strip = WordStrip.For(Remembrancers);

        Assert.Equal(("הַמַּזְכִּרִים", "hamazkirim", "O those [who] cause to remember", "from zakhar: to remember"),
            (strip.Original, strip.Transliteration, strip.English, strip.Root));
    }

    [Fact]
    public void When_KJV_is_live_then_the_strip_uses_the_KJV_wording_and_names_it_for_the_verse_highlight()
    {
        var strip = WordStrip.For(Remembrancers with { Kjv = "ye that make mention" }, kjvLive: true);

        Assert.Equal(("ye that make mention", "ye that make mention"), (strip.English, strip.Phrase));
    }

    [Fact]
    public void When_another_translation_is_live_then_the_strip_uses_STEP_English_and_highlights_nothing()
    {
        var strip = WordStrip.For(Remembrancers with { Kjv = "ye that make mention" }, kjvLive: false);

        Assert.Equal(("O those [who] cause to remember", null), (strip.English, strip.Phrase));
    }

    [Fact]
    public void When_a_meaning_is_picked_then_the_root_line_shows_it_without_its_outline_number()
    {
        Assert.Equal("from zakhar: to mention", WordStrip.For(Remembrancers, meaning: "1c3) to mention").Root);
    }

    [Fact]
    public void When_a_word_has_a_full_entry_then_its_meanings_are_the_short_one_then_each_line_once()
    {
        var word = Remembrancers with
        {
            Entry = Remembrancers.Entry! with { Meaning = "1) to remember, recall\n1a) (Qal) to remember\n1c3) to mention\n1c4) to remember" },
        };

        Assert.Equal(["to remember", "to remember, recall", "(Qal) to remember", "to mention"], WordStrip.Meanings(word));
    }

    [Fact]
    public void When_the_entry_has_stem_headings_and_bare_fragments_then_they_are_not_offered_as_meanings()
    {
        var shomerim = new VerseWord(
            new OriginalWord("Isaiah", 62, 6, 5, "שֹֽׁמְרִ֔ים", "shomerim", "watchmen", "H8104H"),
            new LexiconEntry("H8104H", "שָׁמַר", "shamar", "to keep: guard",
                "1) : guard\n1a) (Qal)\n1a1) to keep, have charge of\n1b) (Niphal)\n1b1) to be on one's guard"));

        Assert.Equal(["to keep: guard", "guard", "to keep, have charge of", "to be on one's guard"], WordStrip.Meanings(shomerim));
    }

    [Fact]
    public void When_a_word_has_no_dictionary_entry_then_the_strip_has_no_root_line()
    {
        Assert.Equal("", WordStrip.For(Remembrancers with { Entry = null }).Root);
    }

    [Fact]
    public void When_a_word_goes_on_the_strip_then_every_screen_shows_it_and_the_verse_layer_is_untouched()
    {
        var layers = new LayerService();
        var projector = layers.Snapshot("display-2");

        layers.SetWord(WordStrip.For(Remembrancers));

        Assert.Equal("hamazkirim", layers.Snapshot("display-2").Word?.Transliteration);
        Assert.Equal("hamazkirim", layers.Snapshot("ndi").Word?.Transliteration);
        Assert.Equal(projector.SlideEnabled, layers.Snapshot("display-2").SlideEnabled);
    }

    [Fact]
    public void When_the_strip_is_cleared_then_no_screen_shows_a_word()
    {
        var layers = new LayerService();
        _ = layers.Snapshot("display-2");
        layers.SetWord(WordStrip.For(Remembrancers));

        layers.SetWord(null);

        Assert.Null(layers.Snapshot("display-2").Word);
        Assert.Null(layers.Snapshot("ndi").Word);
    }
}
