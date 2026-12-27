using System.Reactive;
using System.Reactive.Linq;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using ChurchProjection.Core.Models.Slides;
using ChurchProjection.Core.Models.Theme;
using ChurchProjection.Core.Services;
using ChurchProjection.Infrastructure.Services;
using ChurchProjection.UI.Services;
using ChurchProjection.UI.ViewModels;
using Xunit;

namespace ChurchProjection.Parsing.Tests;

public class HeadlessRenderApp : Application
{
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<HeadlessRenderApp>()
        .UseSkia()
        .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}

[Collection("Headless UI")]
public class NdiCaptureCanvasTests
{
    private const int Width = 1920;
    private const int Height = 1080;

    internal sealed class OneTheme(Theme t) : IThemeService
    {
        public IReadOnlyList<Theme> Themes => [t];
        public IObservable<Unit> Changed => Observable.Never<Unit>();
        public Theme ResolveFor(SlideType s) => t;
        public Theme? GetByName(string n) => t;
        public string GetAssignment(SlideType s) => t.Name;
        public Task SetAssignmentAsync(SlideType s, string n) => Task.CompletedTask;
        public Task AddOrUpdateAsync(Theme x, string? o = null) => Task.CompletedTask;
        public Task DeleteAsync(string n) => Task.CompletedTask;
        public Task LoadAsync() => Task.CompletedTask;
    }

    [Fact]
    public async Task Transparent_lower_third_draws_its_text_in_the_lower_part_and_nothing_above()
    {
        var theme = new Theme
        {
            Name = "Lower Third",
            UsesLayerEditor = true,
            BackgroundKind = ThemeBackgroundKind.Transparent,
            BodyRegion = new ThemeRegion { X = 60, Y = 720, Width = 1800, Height = 272, Visible = true, AutoFit = true },
        };

        using var session = HeadlessUnitTestSession.StartNew(typeof(HeadlessRenderApp));
        var pixels = await session.Dispatch(() => Capture(theme), CancellationToken.None);

        Assert.Equal(0, VisiblePixels(pixels, 0, 700));
        Assert.True(VisiblePixels(pixels, 720, 992) > 1000);
    }

    private static byte[] Capture(Theme theme)
    {
        var projection = new ProjectionService();
        using var feed = new ProjectorViewModel(projection, new OneTheme(theme));
        projection.ProjectSlide(new Slide { Type = SlideType.Scripture, Title = "John 3:16", Body = "For God so loved the world" });
        Dispatcher.UIThread.RunJobs();

        var root = NdiCaptureCanvas.Create(feed);
        var window = new Window { Width = Width, Height = Height, Content = root };
        window.Show();
        window.UpdateLayout();

        using var bitmap = new RenderTargetBitmap(new PixelSize(Width, Height), new Vector(96, 96));
        bitmap.Render(root);
        var pixels = new byte[Width * Height * 4];
        var handle = GCHandle.Alloc(pixels, GCHandleType.Pinned);
        try
        {
            bitmap.CopyPixels(new PixelRect(0, 0, Width, Height), handle.AddrOfPinnedObject(), pixels.Length, Width * 4);
        }
        finally
        {
            handle.Free();
        }
        window.Close();
        return pixels;
    }

    private static int VisiblePixels(byte[] pixels, int fromRow, int toRow)
    {
        var count = 0;
        for (var i = fromRow * Width * 4 + 3; i < toRow * Width * 4; i += 4)
            if (pixels[i] > 0) count++;
        return count;
    }
}
