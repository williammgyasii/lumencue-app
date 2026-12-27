namespace ChurchProjection.Core.Services;

/// <summary>
/// How long to wait before each listening reconnect, and when to give up. The budget counts
/// reconnects since speech was last heard, so a long service with occasional drops never runs out.
/// </summary>
public sealed class SttReconnectBudget
{
    public const int MaxAttempts = 50;
    private const int StepSeconds = 2;
    private const int MaxDelaySeconds = 10;

    public int Attempts { get; private set; }

    /// <summary>The wait before the next reconnect, or null when the budget is spent.</summary>
    public TimeSpan? NextDelay()
    {
        if (Attempts >= MaxAttempts) return null;
        Attempts++;
        return TimeSpan.FromSeconds(Math.Min(StepSeconds * Attempts, MaxDelaySeconds));
    }

    public void Heard() => Attempts = 0;
}
