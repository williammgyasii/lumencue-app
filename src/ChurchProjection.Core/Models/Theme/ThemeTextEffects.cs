namespace ChurchProjection.Core.Models.Theme;

/// <summary>Shadow and outline for one text layer, so the body can differ from the title or footer.</summary>
public sealed class ThemeTextEffects
{
    public bool OutlineEnabled { get; set; }
    public string OutlineColor { get; set; } = "#FF000000";
    public double OutlineWidth { get; set; } = 2;

    public bool ShadowEnabled { get; set; } = true;
    public string ShadowColor { get; set; } = "#FF000000";
    public double ShadowBlur { get; set; } = 8;
    public double ShadowOffsetX { get; set; }
    public double ShadowOffsetY { get; set; } = 2;
    public double ShadowOpacity { get; set; } = 0.85;

    public ThemeTextEffects Clone() => (ThemeTextEffects)MemberwiseClone();
}
