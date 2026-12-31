using System.Collections.Concurrent;

namespace AmbesaSql.Storage.Disk;

/// <summary>
/// The folders the disk created that were not forced yet, on Linux and macOS: a new folder is an entry in the one above, which
/// forcing it does not keep, so <see cref="DiskFolderFlush"/> forces the folder above too, and only then forgets it. On Windows it only
/// creates them: the journal of NTFS keeps those entries.
/// </summary>
internal static class DiskCreatedFolders
{
    private static readonly ConcurrentDictionary<string, bool> NotForced = new ConcurrentDictionary<string, bool>(StringComparer.Ordinal);

    /// <summary>Creates the folder and the ones missing above it, remembering each one it created.</summary>
    public static void Create(string folder)
    {
        if(OperatingSystem.IsWindows())
        {
            Directory.CreateDirectory(folder);
        }
        else
        {
            List<string> missing = new List<string>();
            string? current = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
            while(current is not null && !Directory.Exists(current))
            {
                missing.Add(current);
                current = Path.GetDirectoryName(current);
            }
            Directory.CreateDirectory(folder);
            foreach(string created in missing)
                NotForced[created] = true;
        }
    }

    public static bool IsNotForced(string folder) => NotForced.ContainsKey(folder);

    public static void Forget(string folder) => NotForced.TryRemove(folder, out bool _);

    /// <summary>Forgets the folder and everything under it, which was deleted: what it held is no longer there to force.</summary>
    public static void ForgetUnder(string folder)
    {
        foreach(string created in CreatedUnder(folder))
            Forget(created);
    }

    /// <summary>The folders created under a folder that moved are under its destination now, still to force.</summary>
    public static void MoveUnder(string source, string destination)
    {
        string fullSource = Path.TrimEndingDirectorySeparator(Path.GetFullPath(source));
        string fullDestination = Path.TrimEndingDirectorySeparator(Path.GetFullPath(destination));
        foreach(string created in CreatedUnder(fullSource))
        {
            Forget(created);
            if(created != fullSource)
                NotForced[fullDestination + created[fullSource.Length..]] = true;
        }
    }

    private static List<string> CreatedUnder(string folder)
    {
        List<string> created = new List<string>();
        if(!NotForced.IsEmpty)
        {
            string fullFolder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
            string under = fullFolder + Path.DirectorySeparatorChar;
            created = NotForced.Keys.Where(path => path == fullFolder || path.StartsWith(under, StringComparison.Ordinal)).ToList();
        }
        return created;
    }
}
