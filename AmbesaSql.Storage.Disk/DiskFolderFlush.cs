using System.Runtime.InteropServices;

namespace AmbesaSql.Storage.Disk;

/// <summary>
/// Forces to disk the entries a rename, a new file or a deleted one left in their folders, on Linux and macOS: forcing the file keeps
/// its bytes but not its name in the folder. A folder the disk created (<see cref="DiskCreatedFolders"/>) is an entry in the one
/// above, which is forced too, up to the first one that existed. A missing folder forces the first one above that exists. On macOS it
/// is F_FULLFSYNC, and fsync where the file system does not know it; on Linux, fsync. On Windows
/// the journal of NTFS keeps those entries, and a folder cannot be forced.
/// </summary>
internal static class DiskFolderFlush
{
    private const int READ_ONLY = 0;
    private const int MACOS_FULL_FSYNC = 51;

    [DllImport("libc", EntryPoint = "fcntl", SetLastError = true)]
    private static extern int Control(int descriptor, int command);

    [DllImport("libc", EntryPoint = "open", SetLastError = true)]
    private static extern int OpenFolder(string path, int flags);

    [DllImport("libc", EntryPoint = "fsync", SetLastError = true)]
    private static extern int Synchronize(int descriptor);

    [DllImport("libc", EntryPoint = "close", SetLastError = true)]
    private static extern int Close(int descriptor);

    public static void Flush(IEnumerable<string> folders)
    {
        if(!OperatingSystem.IsWindows())
        {
            foreach(string folder in folders.Select(folder => Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder))).Distinct(StringComparer.Ordinal))
                FlushWithTheCreatedAbove(folder);
        }
    }

    // The folder above is forced before the created one is forgotten: another save that finds it forgotten finds that entry forced.
    private static void FlushWithTheCreatedAbove(string folder)
    {
        string current = FirstExisting(folder);
        FlushOne(current);
        string? above = Path.GetDirectoryName(current);
        while(above is not null && DiskCreatedFolders.IsNotForced(current))
        {
            FlushOne(above);
            DiskCreatedFolders.Forget(current);
            current = above;
            above = Path.GetDirectoryName(current);
        }
    }

    private static string FirstExisting(string folder)
    {
        string current = folder;
        string? above = Path.GetDirectoryName(current);
        while(above is not null && !Directory.Exists(current))
        {
            current = above;
            above = Path.GetDirectoryName(current);
        }
        return current;
    }

    private static void FlushOne(string folder)
    {
        int descriptor = OpenFolder(folder, READ_ONLY);
        if(descriptor < 0)
            throw ErrorOf(folder);
        try
        {
            if(!ReachesTheMedium(descriptor))
                throw ErrorOf(folder);
        }
        finally
        {
            Close(descriptor);
        }
    }

    // On macOS fsync leaves the data in the cache of the drive, which a power loss empties; F_FULLFSYNC empties it, as .NET does to
    // force a file, and a file system that does not know it is forced with fsync.
    private static bool ReachesTheMedium(int descriptor) =>
        (OperatingSystem.IsMacOS() && Control(descriptor, MACOS_FULL_FSYNC) == 0) || Synchronize(descriptor) == 0;

    private static IOException ErrorOf(string folder)
    {
        int error = Marshal.GetLastPInvokeError();
        return new IOException($"The folder '{folder}' could not be forced to disk: {Marshal.GetPInvokeErrorMessage(error)}", error);
    }
}
