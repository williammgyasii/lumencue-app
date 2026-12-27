using ChurchProjection.Core.Bible;
using ChurchProjection.Core.WordStudy;
using Xunit;

namespace ChurchProjection.Parsing.Tests;

public class StepBibleTsvTests
{
    private const string Watchmen = "Isa.62.6#05=L\tשֹֽׁמְרִ֔ים\tsho.me.Rim\twatchmen\t{H8104H}\tHVqrmpa";
    private const string Remembrancers = "Isa.62.6#13=L\tהַ/מַּזְכִּרִים֙\tha./maz.ki.Rim\tO those/ [who] cause to remember\tH9009/{H2142}\tHTd/Vhrmpa";
    private const string Loved = "Jhn.3.16#03=NKO\tἠγάπησεν (ēgapēsen)\tloved\tG0025=V-AAI-3S\tἀγαπάω=to love\tNA28+NA27+Tyn+SBL+WH+Treg+TR+Byz";

    [Fact]
    public void When_Isaiah_62_6_word_5_is_read_then_it_is_watchmen_from_shamar()
    {
        var word = StepBibleTsv.TryParseWord(Watchmen);

        Assert.NotNull(word);
        Assert.Equal(("Isaiah", 62, 6, 5), (word!.Book, word.Chapter, word.Verse, word.Position));
        Assert.Equal("שֹֽׁמְרִ֔ים", word.Original);
        Assert.Equal("shomerim", word.Transliteration);
        Assert.Equal("watchmen", word.English);
        Assert.Equal("H8104H", word.Strong);
    }

    [Fact]
    public void When_a_Hebrew_word_has_a_prefix_then_the_root_is_its_strong_number_and_the_parts_are_joined()
    {
        var word = StepBibleTsv.TryParseWord(Remembrancers)!;

        Assert.Equal("H2142", word.Strong);
        Assert.Equal("הַמַּזְכִּרִים֙", word.Original);
        Assert.Equal("hamazkirim", word.Transliteration);
        Assert.Equal("O those [who] cause to remember", word.English);
    }

    [Fact]
    public void When_John_3_16_word_3_is_read_then_it_is_loved_from_agapao()
    {
        var word = StepBibleTsv.TryParseWord(Loved)!;

        Assert.Equal(("John", 3, 16, 3), (word.Book, word.Chapter, word.Verse, word.Position));
        Assert.Equal("ἠγάπησεν", word.Original);
        Assert.Equal("ēgapēsen", word.Transliteration);
        Assert.Equal("loved", word.English);
        Assert.Equal("G0025", word.Strong);
    }

    [Fact]
    public void When_a_Greek_word_ends_a_clause_then_its_punctuation_is_left_off()
    {
        var word = StepBibleTsv.TryParseWord("Jhn.3.16#07=NKO\tκόσμον, (kosmon)\tworld,\tG2889=N-ASM\tκόσμος=world\tNA28")!;

        Assert.Equal(("κόσμον", "world"), (word.Original, word.English));
    }

    [Theory]
    [InlineData("Isa.62.6#05=K\tשֹֽׁמְרִ֔ים\tsho.me.Rim\twatchmen\t{H8104H}\tHVqrmpa")] // written-only Hebrew form, read as another word
    [InlineData("Jhn.3.16#09=O\tx (x)\tx\tG0001=N\tx=x\tByz")]                           // in neither Nestle-Aland nor the KJV's Greek
    [InlineData("# Jhn.3.16 summary line")]
    [InlineData("TAHOT header text")]
    [InlineData("")]
    public void When_a_line_is_not_a_word_both_Bibles_read_then_it_is_skipped(string line)
    {
        Assert.Null(StepBibleTsv.TryParseWord(line));
    }

    [Fact]
    public void When_a_verse_is_numbered_differently_in_Hebrew_then_the_English_numbering_is_kept()
    {
        var word = StepBibleTsv.TryParseWord("Psa.51.1(51.3)#01=L\tחָנֵּ֣/נִי\tcha.Ne.ni\tBe gracious to/ me\t{H2603A}/H9033\tHVqv2ms")!;

        Assert.Equal(("Psalms", 51, 1), (word.Book, word.Chapter, word.Verse));
    }

    [Theory]
    [InlineData("H8104\tH8104H = a Meaning of\tH8104G\tשָׁמַר\tsha.mar\tH:V\tto keep: guard\t: guard<br>1) to keep", "H8104H", "שָׁמַר", "shamar", "to keep: guard")]
    [InlineData("G0025\tG0025 =\tG0025\tἀγαπάω\tagapaō\tG:V\tto love\t <b>ἀγαπάω</b>", "G0025", "ἀγαπάω", "agapaō", "to love")]
    public void When_a_dictionary_line_is_read_then_it_gives_the_word_and_its_short_meaning(
        string line, string strong, string lemma, string transliteration, string gloss)
    {
        var entry = StepBibleTsv.TryParseLexicon(line);

        Assert.NotNull(entry);
        Assert.Equal((strong, lemma, transliteration, gloss), (entry!.Strong, entry.Lemma, entry.Transliteration, entry.Gloss));
    }

    [Fact]
    public void When_a_Hebrew_dictionary_line_is_read_then_its_full_meaning_is_plain_lines()
    {
        var entry = StepBibleTsv.TryParseLexicon(
            "H2142\tH2142 =\tH2142\tזָכַר\tza.khar\tH:V\tto remember\t1) to remember, recall<br>1a) (Qal) to remember<br>1b) (Niphal) to be remembered");

        Assert.Equal("1) to remember, recall\n1a) (Qal) to remember\n1b) (Niphal) to be remembered", entry!.Meaning);
    }

    [Fact]
    public void When_a_Greek_dictionary_line_is_read_then_tags_and_markers_are_dropped_but_the_text_stays()
    {
        var entry = StepBibleTsv.TryParseLexicon(
            "G0026\tG0026 =\tG0026\tἀγάπη\tagapē\tG:N-F\tlove\t <b>ἀγάπη</b>, -ης, ἡ <BR /> <b>love, goodwill</b>. <BR />__1. <b>Of men's love</b>: <ref='Jhn.13.35'>Jhn.13:35;</ref> &amp; more");

        Assert.Equal("ἀγάπη, -ης, ἡ\nlove, goodwill.\n1. Of men's love: Jhn.13:35; & more", entry!.Meaning);
    }

    [Fact]
    public void When_a_dictionary_line_has_no_full_meaning_then_the_meaning_is_empty()
    {
        Assert.Equal("", StepBibleTsv.TryParseLexicon("H0001\tH0001 =\tH0001\tאָב\tav\tH:N-M\tfather")!.Meaning);
    }

    [Theory]
    [InlineData("Gen", "Genesis")]
    [InlineData("Sng", "Song of Solomon")]
    [InlineData("Ezk", "Ezekiel")]
    [InlineData("1Sa", "1 Samuel")]
    [InlineData("Mrk", "Mark")]
    [InlineData("Php", "Philippians")]
    [InlineData("Jud", "Jude")]
    [InlineData("3Jn", "3 John")]
    public void When_a_STEP_book_code_is_read_then_it_names_the_app_book(string code, string book)
    {
        Assert.Equal(book, StepBibleTsv.TryParseWord($"{code}.1.1#01=L\tא\ta\ta\t{{H0001}}\tH")?.Book);
    }
}
