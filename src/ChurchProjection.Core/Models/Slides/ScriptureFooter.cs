namespace ChurchProjection.Core.Models.Slides;

/// <summary>Reads a scripture slide's footer: "Isaiah 62:6 (KJV)", or just "KJV".</summary>
public static class ScriptureFooter
{
    public static string? Translation(string footer)
    {
        var text = footer.Trim();
        var open = text.LastIndexOf('(');
        if (open >= 0 && text.EndsWith(')')) text = text[(open + 1)..^1].Trim();
        return text.Length > 0 ? text : null;
    }
}
