namespace ChurchProjection.Core.Services;

/// <summary>
/// Brings a picker's list of theme names in line with the theme library one item at a time.
/// Clearing and refilling the list would empty every picker bound to it, and a two-way bound picker
/// writes that empty choice back (a screen's view would fall back to "Follow content").
/// </summary>
public static class ThemeOptionsSync
{
    public static void Apply(IList<string> options, IReadOnlyList<string> names)
    {
        for (var i = options.Count - 1; i >= 0; i--)
        {
            if (!names.Contains(options[i]))
                options.RemoveAt(i);
        }

        for (var i = 0; i < names.Count; i++)
        {
            if (i < options.Count && options[i] == names[i])
                continue;

            var existing = IndexOf(options, names[i], i);
            if (existing >= 0)
                options.RemoveAt(existing);
            options.Insert(i, names[i]);
        }

        while (options.Count > names.Count)
            options.RemoveAt(options.Count - 1);
    }

    private static int IndexOf(IList<string> options, string name, int from)
    {
        for (var i = from; i < options.Count; i++)
        {
            if (options[i] == name)
                return i;
        }
        return -1;
    }
}
