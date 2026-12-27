using ChurchProjection.Core.Services;
using Xunit;

namespace ChurchProjection.Parsing.Tests;

public class LyricFollowWindowTests
{
    [Fact]
    public void When_words_are_still_being_sung_then_they_count_before_the_sentence_finishes()
    {
        var window = LyricFollow.Window([], "you are my peace you are", 12);

        Assert.Equal(["you", "are", "my", "peace", "you", "are"], window);
    }

    [Fact]
    public void When_a_sentence_finished_earlier_then_the_new_words_follow_its_end()
    {
        var window = LyricFollow.Window(["i", "am", "complete", "in", "you"], "you are my peace", 6);

        Assert.Equal(["in", "you", "you", "are", "my", "peace"], window);
    }

    [Fact]
    public void When_more_words_than_fit_are_heard_then_only_the_latest_are_kept()
    {
        var window = LyricFollow.Window([], "one two three four five", 3);

        Assert.Equal(["three", "four", "five"], window);
    }

    [Fact]
    public void When_a_slide_is_being_sung_then_the_in_progress_words_find_it()
    {
        var slides = new[]
        {
            LyricFollow.Tokenize("I am satisfied in your love"),
            LyricFollow.Tokenize("You are my peace, you are my friend"),
        };

        var eval = LyricFollow.Evaluate(slides, LyricFollow.Window([], "you are my peace you are my", 12));

        Assert.Equal(1, eval.BestIndex);
    }
}
