namespace ChurchProjection.Core.Services;

/// <summary>
/// Finds the NDI native library churches already installed (NDI Tools / Runtime).
/// The P/Invoke name is <c>NDILib</c>, but the file on disk is <see cref="WindowsLibraryFile"/> on Windows
/// and <c>libndi.dylib</c> on Mac, so neither is found by name alone.
/// </summary>
public static class NdiRuntimeLocator
{
    public const string WindowsLibraryFile = "Processing.NDI.Lib.x64.dll";

    /// <summary>Where NDI Tools (and OBS's NDI plugin) put the library on a Mac, then where the SDK does.</summary>
    public static readonly string[] MacLibraryPaths =
    [
        "/usr/local/lib/libndi.dylib",
        "/Library/NDI SDK for Apple/lib/macOS/libndi.dylib",
    ];

    public static string? FindMacLibrary(params string[] paths) => paths.FirstOrDefault(File.Exists);

    public static string? FindWindowsLibrary(
        string? runtimeDirV6,
        string? runtimeDirV5,
        params string[] extraRoots)
    {
        foreach (var dir in Candidates(runtimeDirV6, runtimeDirV5, extraRoots))
        {
            var path = Path.Combine(dir, WindowsLibraryFile);
            if (File.Exists(path))
                return path;
        }

        return null;
    }

    /// <summary>Puts the library's directory first on PATH so the NDI wrapper can load it by file name.</summary>
    public static string WithLibraryDirectoryFirst(string? pathVariable, string libraryPath)
    {
        var dir = Path.GetDirectoryName(libraryPath);
        if (string.IsNullOrEmpty(dir))
            return pathVariable ?? "";

        var current = pathVariable ?? "";
        var parts = current.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length > 0 && string.Equals(parts[0], dir, StringComparison.OrdinalIgnoreCase))
            return current;

        return string.IsNullOrEmpty(current) ? dir : dir + Path.PathSeparator + current;
    }

    private static IEnumerable<string> Candidates(
        string? runtimeDirV6,
        string? runtimeDirV5,
        string[] extraRoots)
    {
        if (!string.IsNullOrWhiteSpace(runtimeDirV6))
            yield return runtimeDirV6.Trim();
        if (!string.IsNullOrWhiteSpace(runtimeDirV5))
            yield return runtimeDirV5.Trim();
        foreach (var root in extraRoots)
        {
            if (!string.IsNullOrWhiteSpace(root))
                yield return root.Trim();
        }
    }
}
