using System.Text.RegularExpressions;

namespace ChurchProjection.Infrastructure.Parsing;

/// <summary>
/// Strips the cues worship teams write into lyric sheets so they never reach the screen:
/// who sings (<c>Me (X1)</c>, <c>Choir (x2)</c>, <c>Me only</c>), repeat marks (<c>(x2)</c>, <c>Repeat</c>)
/// and directions after a section word (<c>Bridge as many times as called</c> becomes <c>Bridge</c>).
/// Lines are only removed when they hold nothing but a cue, so a lyric that starts with "Me" or "All" stays.
/// </summary>
public static partial class LyricCueCleaner
{
    private const string Repeat = @"(?:\(?\s*[x×]\s*\d+\s*\)?|\(?\s*\d+\s*[x×]\s*\)?)";

    [GeneratedRegex(
        @"^\s*\(?\s*(?:me|choir|leader|lead|lead singer|worship leader|wl|all|everyone|congregation|cong|men|women|ladies|guys|solo|band|singers|bgv|backups?)"
        + @"\s*(?:only)?\s*" + Repeat + @"?\s*\)?\s*:?\s*$",
        RegexOptions.IgnoreCase)]
    private static partial Regex SingerCue();

    [GeneratedRegex(@"^\s*\(?\s*(?:[x×]\s*\d+|\d+\s*[x×]|repeat(?:\s+\d+\s*[x×]?)?|rpt)\s*\)?\s*:?\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex RepeatOnly();

    [GeneratedRegex(@"\s*(?:\(\s*[x×]\s*\d+\s*\)|\s[x×]\d+)\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex TrailingRepeat();

    [GeneratedRegex(
        @"^\s*\[?\s*((?:verse|chorus|bridge|pre[- ]?chorus|tag|outro|intro|refrain|interlude|vamp|ending)\s*\d*)\s*\]?\s*[:\-–]?\s*"
        + @"(?:" + Repeat + @".*|as many times.*|repeat.*|\(.*\))$",
        RegexOptions.IgnoreCase)]
    private static partial Regex SectionWithDirections();

    public static string Clean(string rawLyrics)
    {
        if (string.IsNullOrEmpty(rawLyrics)) return rawLyrics;

        var kept = new List<string>();
        foreach (var raw in rawLyrics.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
        {
            var line = raw.TrimEnd();
            if (line.Length == 0) { kept.Add(line); continue; }
            if (SingerCue().IsMatch(line) || RepeatOnly().IsMatch(line)) continue;

            var section = SectionWithDirections().Match(line);
            if (section.Success) { kept.Add(section.Groups[1].Value.Trim()); continue; }

            kept.Add(TrailingRepeat().Replace(line, string.Empty));
        }
        return string.Join("\n", kept).Trim();
    }
}
