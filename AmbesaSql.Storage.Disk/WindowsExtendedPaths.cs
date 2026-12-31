namespace AmbesaSql.Storage.Disk;

/// <summary>
/// The \\?\ prefix a direct call of Windows needs for a path longer than MAX_PATH when LongPathsEnabled is 0, the default; .NET puts
/// it itself. The full path is measured, not the one that arrives: a short relative path can be a full one over 260 characters.
/// </summary>
internal static class WindowsExtendedPaths
{
    private const int MAXIMUM_PATH = 248;
    private const string EXTENDED_PREFIX = @"\\?\";
    private const string EXTENDED_SHARE_PREFIX = @"\\?\UNC\";
    private const string SHARE_PREFIX = @"\\";

    public static string Of(string path)
    {
        string extended = path;
        if(!path.StartsWith(EXTENDED_PREFIX, StringComparison.Ordinal))
        {
            string fullPath = Path.GetFullPath(path);
            if(fullPath.Length >= MAXIMUM_PATH)
                extended = fullPath.StartsWith(SHARE_PREFIX, StringComparison.Ordinal) ? EXTENDED_SHARE_PREFIX + fullPath[SHARE_PREFIX.Length..] : EXTENDED_PREFIX + fullPath;
        }
        return extended;
    }
}
