namespace AmbesaSql.Storage.Disk;

/// <summary>
/// A full path with every symbolic link of it replaced by where it leads, to read the path where the mount table can find it.
/// What does not exist stays as written. A chain of links longer than the system follows is left where it stopped.
/// </summary>
internal static class UnixPathLinks
{
    private const int LONGEST_CHAIN_OF_LINKS = 40;

    public static string Resolved(string fullPath) => Resolved(fullPath, 0);

    private static string Resolved(string fullPath, int linksFollowed)
    {
        string resolved = Path.GetPathRoot(fullPath)!;
        foreach(string name in fullPath[resolved.Length..].Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries))
        {
            string next = Path.Combine(resolved, name);
            string? link = linksFollowed < LONGEST_CHAIN_OF_LINKS ? new DirectoryInfo(next).LinkTarget : null;
            resolved = link is null ? next : Resolved(Path.GetFullPath(link, resolved), linksFollowed + 1);
        }
        return resolved;
    }
}
