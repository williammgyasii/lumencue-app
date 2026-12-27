using ChurchProjection.Core.Services;
using Xunit;

namespace ChurchProjection.Parsing.Tests;

public class DeferredClickTests
{
    private static readonly TimeSpan Window = TimeSpan.FromMilliseconds(40);

    [Fact]
    public async Task Wait_WithNoSecondClick_ReportsASingleClick()
    {
        var click = new DeferredClick();

        Assert.True(await click.WaitForSingleAsync(Window));
    }

    [Fact]
    public async Task Wait_CancelledByADoubleClick_ReportsNoSingleClick()
    {
        var click = new DeferredClick();

        var waiting = click.WaitForSingleAsync(Window);
        click.Cancel();

        Assert.False(await waiting);
    }

    [Fact]
    public async Task Wait_ANewClickReplacesTheOneStillWaiting()
    {
        var click = new DeferredClick();

        var first = click.WaitForSingleAsync(Window);
        var second = click.WaitForSingleAsync(Window);

        Assert.False(await first);
        Assert.True(await second);
    }

    [Fact]
    public async Task Cancel_AfterTheWindowPassed_DoesNotUndoTheSingleClick()
    {
        var click = new DeferredClick();

        var result = await click.WaitForSingleAsync(Window);
        click.Cancel();

        Assert.True(result);
    }

    [Fact]
    public void Cancel_WithNothingWaiting_DoesNothing()
    {
        var click = new DeferredClick();

        click.Cancel();
    }
}
