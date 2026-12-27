using ChurchProjection.Core.Models.Content;
using ChurchProjection.Core.WordStudy;
using ChurchProjection.UI.ViewModels.Operator;
using Xunit;

namespace ChurchProjection.Parsing.Tests;

public class WordStudyPanelTests
{
    private static readonly VerseWord Watchmen = new(
        new OriginalWord("Isaiah", 62, 6, 5, "שֹֽׁמְרִ֔ים", "shomerim", "watchmen", "H8104H"),
        new LexiconEntry("H8104H", "שָׁמַר", "shamar", "to keep: guard"));

    private static readonly VerseWord Remembrancers = new(
        new OriginalWord("Isaiah", 62, 6, 13, "הַמַּזְכִּרִים֙", "hamazkirim", "O those [who] cause to remember", "H2142"),
        new LexiconEntry("H2142", "זָכַר", "zakhar", "to remember"));

    private static readonly VerseWord Loved = new(
        new OriginalWord("John", 3, 16, 3, "ἠγάπησεν", "ēgapēsen", "loved", "G0025"),
        new LexiconEntry("G0025", "ἀγαπάω", "agapaō", "to love"));

    private static readonly ScriptureReference Isaiah62v6 = new("Isaiah", 62, 6, null);
    private static readonly ScriptureReference John3v16 = new("John", 3, 16, null);

    private sealed class FakeWords : IWordStudySource
    {
        public readonly Dictionary<string, TaskCompletionSource<IReadOnlyList<VerseWord>>> Pending = [];
        public int Calls;

        public Task<IReadOnlyList<VerseWord>> WordsForVerseAsync(string book, int chapter, int verse, CancellationToken ct = default)
        {
            Calls++;
            var key = $"{book} {chapter}:{verse}";
            if (!Pending.TryGetValue(key, out var answer))
                Pending[key] = answer = new TaskCompletionSource<IReadOnlyList<VerseWord>>();
            return answer.Task;
        }

        public void Answer(string key, params VerseWord[] words) => Pending[key].SetResult(words);
    }

    [Fact]
    public async Task When_Isaiah_62_6_goes_live_then_its_Hebrew_words_are_listed_in_order()
    {
        var source = new FakeWords();
        var panel = new WordStudyViewModel(source);

        var showing = panel.ShowVerseAsync(Isaiah62v6);
        Assert.Equal("Loading Hebrew and Greek words…", panel.Status);
        source.Answer("Isaiah 62:6", Watchmen, Remembrancers);
        await showing;

        Assert.True(panel.HasWords);
        Assert.Equal(["watchmen", "O those [who] cause to remember"], panel.Words.Select(w => w.Word.English));
    }

    private static async Task<WordStudyViewModel> ShowingIsaiah62v6(string translation, FakeWords? source = null)
    {
        source ??= new FakeWords();
        var panel = new WordStudyViewModel(source);
        var showing = panel.ShowVerseAsync(Isaiah62v6, translation);
        source.Answer("Isaiah 62:6",
            Watchmen with { Kjv = "watchmen", Entry = Watchmen.Entry! with { Meaning = "1) to watch for, to wait for" } },
            Remembrancers with { Kjv = "ye that make mention" });
        await showing;
        return panel;
    }

    [Fact]
    public async Task When_Isaiah_62_6_is_live_in_KJV_then_mazkirim_reads_ye_that_make_mention_with_STEP_English_beside_it()
    {
        var panel = await ShowingIsaiah62v6("KJV");

        var mazkirim = panel.Words[1];
        Assert.Equal(("ye that make mention", "O those [who] cause to remember"), (mazkirim.English, mazkirim.Literal));
    }

    [Fact]
    public async Task When_Isaiah_62_6_is_live_in_AMP_then_the_words_read_STEP_English()
    {
        var panel = await ShowingIsaiah62v6("AMP");

        Assert.Equal(("O those [who] cause to remember", ""), (panel.Words[1].English, panel.Words[1].Literal));
    }

    [Fact]
    public async Task When_the_same_verse_switches_from_KJV_to_AMP_then_the_wording_changes_without_a_new_lookup()
    {
        var source = new FakeWords();
        var panel = await ShowingIsaiah62v6("KJV", source);

        await panel.ShowVerseAsync(Isaiah62v6, "AMP");

        Assert.Equal("O those [who] cause to remember", panel.Words[1].English);
        Assert.Equal(1, source.Calls);
    }

    [Fact]
    public async Task When_the_live_verse_switches_to_NIV_then_the_live_word_rewords_to_STEP_English_and_back_in_KJV()
    {
        var panel = await ShowingIsaiah62v6("KJV");
        panel.MarkLive(panel.Words[1], "1c3) to mention");

        Assert.True(await panel.ShowVerseAsync(Isaiah62v6, "NIV"));
        Assert.Equal(("O those [who] cause to remember", null, "from zakhar: to mention"),
            (panel.LiveStrip?.English, panel.LiveStrip?.Phrase, panel.LiveStrip?.Root));

        Assert.True(await panel.ShowVerseAsync(Isaiah62v6, "KJV"));
        Assert.Equal(("ye that make mention", "ye that make mention", "from zakhar: to mention"),
            (panel.LiveStrip?.English, panel.LiveStrip?.Phrase, panel.LiveStrip?.Root));
    }

    [Fact]
    public async Task When_a_meaning_is_picked_then_only_that_meaning_is_marked_on_the_live_word()
    {
        var panel = await ShowingIsaiah62v6("KJV");
        var shomerim = panel.Words[0];

        panel.MarkLive(shomerim, "to watch for, to wait for");

        Assert.Equal([false, true], shomerim.Meanings.Select(m => m.IsLive));
    }

    [Fact]
    public async Task When_a_word_goes_live_by_double_click_then_its_short_meaning_is_marked()
    {
        var panel = await ShowingIsaiah62v6("KJV");
        var shomerim = panel.Words[0];

        panel.MarkLive(shomerim);

        Assert.True(shomerim.Meanings[0].IsLive);
    }

    [Fact]
    public async Task When_another_word_goes_live_then_the_first_word_has_no_meaning_marked()
    {
        var panel = await ShowingIsaiah62v6("KJV");
        panel.MarkLive(panel.Words[0]);

        panel.MarkLive(panel.Words[1]);

        Assert.All(panel.Words[0].Meanings, m => Assert.False(m.IsLive));
    }

    [Fact]
    public async Task When_the_same_verse_comes_back_in_the_same_translation_then_nothing_is_reworded()
    {
        var panel = await ShowingIsaiah62v6("KJV");
        panel.MarkLive(panel.Words[1]);

        Assert.False(await panel.ShowVerseAsync(Isaiah62v6, "KJV"));
    }

    [Fact]
    public async Task When_a_word_goes_live_then_only_that_word_is_marked_and_a_new_verse_clears_the_mark()
    {
        var source = new FakeWords();
        var panel = await ShowingIsaiah62v6("KJV", source);

        panel.MarkLive(panel.Words[1]);
        Assert.Equal([false, true], panel.Words.Select(w => w.IsLive));

        var next = panel.ShowVerseAsync(John3v16, "KJV");
        source.Answer("John 3:16", Loved);
        await next;
        Assert.All(panel.Words, w => Assert.False(w.IsLive));
    }

    [Fact]
    public async Task When_a_verse_has_a_grammar_marker_with_no_English_then_it_is_left_out_of_the_list()
    {
        var source = new FakeWords();
        var panel = new WordStudyViewModel(source);
        var marker = new VerseWord(new OriginalWord("Isaiah", 62, 6, 14, "אֶת", "'et-", "<obj.>", "H0853"), null);

        var showing = panel.ShowVerseAsync(Isaiah62v6);
        source.Answer("Isaiah 62:6", Remembrancers, marker);
        await showing;

        Assert.Equal(["O those [who] cause to remember"], panel.Words.Select(w => w.Word.English));
    }

    [Fact]
    public async Task When_a_song_replaces_the_verse_then_the_words_are_cleared()
    {
        var source = new FakeWords();
        var panel = new WordStudyViewModel(source);
        var showing = panel.ShowVerseAsync(Isaiah62v6);
        source.Answer("Isaiah 62:6", Watchmen);
        await showing;

        await panel.ShowVerseAsync(null);

        Assert.False(panel.HasWords);
        Assert.Equal("Put a verse live to see its Hebrew or Greek words.", panel.Status);
    }

    [Fact]
    public async Task When_the_same_verse_goes_live_again_then_the_words_are_not_looked_up_again()
    {
        var source = new FakeWords();
        var panel = new WordStudyViewModel(source);
        var showing = panel.ShowVerseAsync(Isaiah62v6);
        source.Answer("Isaiah 62:6", Watchmen);
        await showing;

        await panel.ShowVerseAsync(Isaiah62v6);

        Assert.Equal(1, source.Calls);
    }

    [Fact]
    public async Task When_a_slow_answer_for_an_earlier_verse_arrives_late_then_the_newer_verse_stays()
    {
        var source = new FakeWords();
        var panel = new WordStudyViewModel(source);

        var first = panel.ShowVerseAsync(Isaiah62v6);
        var second = panel.ShowVerseAsync(John3v16);
        source.Answer("John 3:16", Loved);
        await second;
        source.Answer("Isaiah 62:6", Watchmen);
        await first;

        Assert.Equal(["loved"], panel.Words.Select(w => w.Word.English));
    }

    [Fact]
    public async Task When_the_words_cannot_be_loaded_then_the_panel_says_so_and_stays_usable()
    {
        var source = new FakeWords();
        var panel = new WordStudyViewModel(source);

        var showing = panel.ShowVerseAsync(Isaiah62v6);
        source.Pending["Isaiah 62:6"].SetException(new HttpRequestException("offline"));
        await showing;

        Assert.False(panel.HasWords);
        Assert.Equal("Couldn't load the Hebrew and Greek words. Check the internet, then put the verse live again.", panel.Status);
    }
}
