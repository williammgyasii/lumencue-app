namespace ChurchProjection.UI.Services;

/// <summary>Which target's clip a screen should be heard playing: the same one it is showing.</summary>
public static class MediaAudioRoute
{
    /// <summary>The screen's own media when it has some, else the All-screens media.</summary>
    public static string SourceFor(string screenKey, Func<string, bool> hasMedia) =>
        hasMedia(screenKey) ? screenKey : MediaTarget.AllScreens;
}
