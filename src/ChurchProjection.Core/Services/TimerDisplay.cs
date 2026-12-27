namespace ChurchProjection.Core.Services;

/// <summary>What the on-screen timer reads. Null once it has run out: the timer disappears rather than
/// holding on 0:00. Part of a second rounds up, so the last thing shown is 0:01.</summary>
public static class TimerDisplay
{
    public static string? Format(TimeSpan remaining)
    {
        if (remaining <= TimeSpan.Zero) return null;

        var total = (long)Math.Ceiling(remaining.TotalSeconds);
        var hours = total / 3600;
        var minutes = total % 3600 / 60;
        var seconds = total % 60;
        return hours > 0 ? $"{hours}:{minutes:00}:{seconds:00}" : $"{minutes}:{seconds:00}";
    }
}
