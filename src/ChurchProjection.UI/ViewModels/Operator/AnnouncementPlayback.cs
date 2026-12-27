using ChurchProjection.Core.Models.Projection;
using ChurchProjection.UI.Services.Video;

namespace ChurchProjection.UI.ViewModels.Operator;

/// <summary>Live play request for a Media-tab clip: once through with audio, never a silent loop.</summary>
public static class AnnouncementPlayback
{
    /// <summary>A live clip fills the screen, so it is decoded at the full 1080p canvas.</summary>
    public const int MaxWidth = 1920;
    public const int MaxHeight = 1080;

    public static VideoPlayRequest? RequestFor(AnnouncementMedia item, string? audioDeviceId, bool shareAudio = false)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (item.Kind != AnnouncementMediaKind.Video || string.IsNullOrWhiteSpace(item.Path))
            return null;

        return new VideoPlayRequest(item.Path, Loop: false, Audio: true, AudioDeviceId: audioDeviceId,
            MaxWidth: MaxWidth, MaxHeight: MaxHeight, ShareAudio: shareAudio);
    }
}
