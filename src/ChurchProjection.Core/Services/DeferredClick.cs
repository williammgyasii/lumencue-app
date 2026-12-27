namespace ChurchProjection.Core.Services;

/// <summary>
/// Holds a single click back for the double-click window, so a card whose single click changes the
/// view (and moves what sits under the pointer) can still be double-clicked. Only the latest click waits.
/// </summary>
public sealed class DeferredClick
{
    private CancellationTokenSource? _pending;

    public async Task<bool> WaitForSingleAsync(TimeSpan window)
    {
        _pending?.Cancel();
        var pending = new CancellationTokenSource();
        _pending = pending;
        try
        {
            await Task.Delay(window, pending.Token);
            return true;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
        finally
        {
            if (ReferenceEquals(_pending, pending)) _pending = null;
            pending.Dispose();
        }
    }

    public void Cancel() => _pending?.Cancel();
}
