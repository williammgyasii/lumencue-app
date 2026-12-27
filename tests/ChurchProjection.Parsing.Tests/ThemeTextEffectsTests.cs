using System.Reactive;
using System.Reactive.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using Avalonia.Headless;
using ChurchProjection.Core.Models.Slides;
using ChurchProjection.Core.Models.Theme;
using ChurchProjection.Core.Services;
using ChurchProjection.Infrastructure.Services;
using ChurchProjection.UI.ViewModels;
using Xunit;

namespace ChurchProjection.Parsing.Tests;

[Collection("Headless UI")]
public class ThemeTextEffectsTests
{
    private static ThemeRegion Box() => new() { Width = 800, Height = 200 };

    private sealed class MemoryThemes(Theme t) : IThemeService
    {
        private readonly List<Theme> _themes = [t];
        public IReadOnlyList<Theme> Themes => _themes;
        public IObservable<Unit> Changed => Observable.Never<Unit>();
        public Theme ResolveFor(SlideType s) => _themes[0];
        public Theme? GetByName(string n) => _themes.FirstOrDefault(x => x.Name == n);
        public string GetAssignment(SlideType s) => _themes[0].Name;
        public Task SetAssignmentAsync(SlideType s, string n) => Task.CompletedTask;
        public Task AddOrUpdateAsync(Theme x, string? o = null) { _themes[0] = x; return Task.CompletedTask; }
        public Task DeleteAsync(string n) => Task.CompletedTask;
        public Task LoadAsync() => Task.CompletedTask;
    }

    [Fact]
    public void When_a_saved_theme_has_no_layer_effects_then_every_layer_uses_the_theme_ones()
    {
        var theme = new Theme { ShadowEnabled = false, OutlineEnabled = true, OutlineColor = "#FF112233", OutlineWidth = 3 };

        var effects = theme.ResolveTextEffects(Box());

        Assert.False(effects.ShadowEnabled);
        Assert.True(effects.OutlineEnabled);
        Assert.Equal("#FF112233", effects.OutlineColor);
        Assert.Equal(3, effects.OutlineWidth);
    }

    [Fact]
    public void When_a_saved_theme_had_an_outline_then_its_footer_still_has_none()
    {
        var theme = new Theme { OutlineEnabled = true };

        Assert.False(theme.ResolveTextEffects(null, isFooter: true).OutlineEnabled);
    }

    [Fact]
    public void When_a_theme_is_copied_then_the_copy_has_its_own_effects()
    {
        var theme = new Theme { BodyRegion = Box() };
        theme.EnsureLayerEffects();

        var copy = theme.Clone();
        copy.BodyRegion!.Effects!.ShadowEnabled = false;

        Assert.True(theme.BodyRegion!.Effects!.ShadowEnabled);
    }

    [Fact]
    public void When_a_saved_theme_still_has_bindings_then_it_loads()
    {
        const string json = """{"Name":"Old","BodyRegion":{"Width":800,"Height":200,"ScriptureField":"Body","SongField":"None"}}""";
        var options = new JsonSerializerOptions { Converters = { new JsonStringEnumConverter() } };

        var theme = JsonSerializer.Deserialize<Theme>(json, options)!;

        Assert.Equal(800, theme.BodyRegion!.Width);
        Assert.Null(theme.BodyRegion.Effects);
    }

    [Fact]
    public async Task When_the_body_shadow_is_turned_off_and_saved_then_only_the_body_loses_it_and_the_save_is_announced()
    {
        var themes = new MemoryThemes(new Theme
        {
            Name = "Sunday", UsesLayerEditor = true, ShadowEnabled = true, TitleRegion = Box(), BodyRegion = Box(),
        });

        using var session = HeadlessUnitTestSession.StartNew(typeof(HeadlessRenderApp));
        var (events, titleOnScreen, bodyOnScreen) = await session.Dispatch(async () =>
        {
            using var studio = new ThemeStudioViewModel(themes);
            var log = new List<string>();
            studio.Saved += name => log.Add($"saved {name}");
            studio.CloseRequested += () => log.Add("closed");

            studio.SelectedRegion = RegionKind.Body;
            studio.SelShadowEnabled = false;
            var title = studio.Preview.TitleRegion.TextShadow;
            var body = studio.Preview.BodyRegion.TextShadow;
            await studio.SaveThemeCommand.Execute();
            return (log, title, body);
        }, CancellationToken.None);

        Assert.NotNull(titleOnScreen);
        Assert.Null(bodyOnScreen);
        Assert.False(themes.Themes[0].BodyRegion!.Effects!.ShadowEnabled);
        Assert.True(themes.Themes[0].TitleRegion!.Effects!.ShadowEnabled);
        Assert.Equal(["saved Sunday", "closed"], events);
    }
}
