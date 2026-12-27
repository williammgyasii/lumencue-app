namespace ChurchProjection.Core.Bible;

/// <summary>
/// A booth can narrow the translation picker to the few its pastor uses (setting
/// <c>bible_picker_translations</c>, comma-separated, in picker order). With no usable list
/// the picker shows everything, so a bad setting never leaves it empty.
/// </summary>
public static class BiblePickerShortlist
{
    public const string SettingKey = "bible_picker_translations";

    public static IReadOnlyList<string> Apply(IReadOnlyList<string> available, string? saved)
    {
        var shortlist = (saved ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(code => available.FirstOrDefault(a => string.Equals(a, code, StringComparison.OrdinalIgnoreCase)))
            .OfType<string>()
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        return shortlist.Count > 0 ? shortlist : available;
    }
}
