using ChurchProjection.Core.Services;
using Xunit;

namespace ChurchProjection.Parsing.Tests;

public class SttReconnectBudgetTests
{
    [Fact]
    public void Delays_grow_by_two_seconds_and_cap_at_ten()
    {
        var budget = new SttReconnectBudget();

        var delays = Enumerable.Range(0, 7).Select(_ => budget.NextDelay()!.Value.TotalSeconds).ToList();

        Assert.Equal([2, 4, 6, 8, 10, 10, 10], delays);
    }

    [Fact]
    public void Gives_up_after_fifty_reconnects_with_nothing_heard()
    {
        var budget = new SttReconnectBudget();
        for (var i = 0; i < SttReconnectBudget.MaxAttempts; i++)
            Assert.NotNull(budget.NextDelay());

        Assert.Null(budget.NextDelay());
    }

    [Fact]
    public void Hearing_speech_resets_the_budget_so_a_long_sermon_keeps_listening()
    {
        var budget = new SttReconnectBudget();
        for (var i = 0; i < SttReconnectBudget.MaxAttempts; i++)
            budget.NextDelay();

        budget.Heard();

        Assert.Equal(2, budget.NextDelay()!.Value.TotalSeconds);
        Assert.Equal(1, budget.Attempts);
    }
}
