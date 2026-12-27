using Avalonia.Controls;
using ChurchProjection.Core.Services;
using ChurchProjection.UI.ViewModels;
using ChurchProjection.UI.Views;

namespace ChurchProjection.UI.Services;

/// <summary>
/// The program view NDI captures, laid out at the full canvas size whatever the display's scaling.
/// Shrinking it and scaling it back up makes Avalonia skip any text box below the shrunken height,
/// which on a Retina display drops everything in the lower half (a whole lower third).
/// </summary>
public static class NdiCaptureCanvas
{
    public static Control Create(ProjectorViewModel programFeed) => new ProjectorView
    {
        DataContext = programFeed,
        Width = NdiCaptureWindowChrome.Width,
        Height = NdiCaptureWindowChrome.Height,
    };
}
