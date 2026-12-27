using System.Text.Encodings.Web;
using System.Text.Json;
using ChurchProjection.Core.Models.Slides;

namespace ChurchProjection.Core.Services;

/// <summary>
/// Turns what was heard, what the app suggested and what went on screen into one JSON line each,
/// so a service can be replayed later to see which references the app missed. Returns null for
/// events not worth a line (silence, a suggestion refresh, a blank or repeated slide).
/// </summary>
public sealed class SermonLog
{
    public const string SettingKey = "sermon_log_enabled";

    private static readonly TimeSpan RepeatDetectionAfter = TimeSpan.FromMinutes(5);

    private static readonly JsonSerializerOptions Json = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private readonly Dictionary<string, DateTimeOffset> _lastDetected = new();
    private (SlideType Type, string Title, string Body)? _lastLive;

    public string? Heard(DateTimeOffset at, string text) =>
        string.IsNullOrWhiteSpace(text)
            ? null
            : Line(new { t = at, kind = "heard", text = text.Trim() });

    public string? Detected(DateTimeOffset at, AiSuggestion suggestion)
    {
        if (_lastDetected.TryGetValue(suggestion.ContentId, out var last) && at - last < RepeatDetectionAfter)
            return null;
        _lastDetected[suggestion.ContentId] = at;
        return Line(new
        {
            t = at, kind = "detected", title = suggestion.Title, footer = suggestion.Footer,
            score = Math.Round(suggestion.Score, 3), match = suggestion.MatchType,
        });
    }

    public string? Live(DateTimeOffset at, Slide slide)
    {
        if (slide.Type == SlideType.Blank || (slide.Title.Length == 0 && slide.Body.Length == 0))
            return null;
        var key = (slide.Type, slide.Title, slide.Body);
        if (_lastLive == key) return null;
        _lastLive = key;
        return Line(new
        {
            t = at, kind = "live", type = slide.Type.ToString(), title = slide.Title, footer = slide.Footer,
            body = slide.Body.Length > 200 ? slide.Body[..200] : slide.Body,
        });
    }

    private static string Line(object value) => JsonSerializer.Serialize(value, Json);
}
