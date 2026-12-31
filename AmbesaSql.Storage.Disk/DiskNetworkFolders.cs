namespace AmbesaSql.Storage.Disk;

/// <summary>
/// Whether a folder of the disk is on a network share, each system in its own way. A folder that does not exist yet goes
/// where its nearest existing parent is.
/// </summary>
internal static class DiskNetworkFolders
{
    private const string LINUX_MOUNTS_FILE = "/proc/self/mounts";

    public static bool IsNetworkFolder(string folder)
    {
        string fullPath = Path.GetFullPath(folder);
        bool isNetwork;
        if(OperatingSystem.IsWindows())
            isNetwork = WindowsNetworkFolders.IsNetworkFolder(fullPath, NearestExistingFolder);
        else if(OperatingSystem.IsLinux())
            isNetwork = LinuxMountTable.IsNetworkFolder(UnixPathLinks.Resolved(fullPath), File.ReadAllText(LINUX_MOUNTS_FILE));
        else
            isNetwork = new DriveInfo(NearestExistingFolder(fullPath) ?? fullPath).DriveType == DriveType.Network;
        return isNetwork;
    }

    private static string? NearestExistingFolder(string fullPath)
    {
        string? folder = fullPath;
        while(folder is not null && !Directory.Exists(folder))
            folder = Path.GetDirectoryName(folder);
        return folder;
    }
}
