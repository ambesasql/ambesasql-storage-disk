using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace AmbesaSql.Storage.Disk;

/// <summary>
/// A network folder on Windows: a UNC path, a mapped drive, or a folder whose final path, the one the system reaches through
/// symbolic links, junctions, SUBST and mapped drives, is a UNC path. The drive answers for a mapping that is disconnected.
/// </summary>
[System.Runtime.Versioning.SupportedOSPlatform("windows")]
internal static class WindowsNetworkFolders
{
    private const string UNC_PREFIX = @"\\";
    private const string EXTENDED_PREFIX = @"\\?\";
    private const string DEVICE_PREFIX = @"\\.\";
    private const string EXTENDED_UNC_PREFIX = @"\\?\UNC\";
    private const uint SHARE_ANYTHING = 7;
    private const uint OPEN_EXISTING = 3;
    private const uint FILE_FLAG_BACKUP_SEMANTICS = 0x02000000;
    private const uint VOLUME_NAME_DOS = 0;
    private const int LONGEST_PATH = 32768;

    // A UNC path is told by its text alone: looking for its folder would connect to the other machine.
    public static bool IsNetworkFolder(string fullPath, Func<string, string?> nearestExistingFolderOf) =>
        IsUncPath(fullPath) || IsOnNetworkDrive(fullPath)
        || (nearestExistingFolderOf(fullPath) is string nearestExistingFolder && FinalPathOf(nearestExistingFolder) is string finalPath && IsUncPath(finalPath));

    public static bool IsUncPath(string path) =>
        path.StartsWith(EXTENDED_UNC_PREFIX, StringComparison.OrdinalIgnoreCase)
        || (path.StartsWith(UNC_PREFIX, StringComparison.Ordinal) && !path.StartsWith(EXTENDED_PREFIX, StringComparison.Ordinal) && !path.StartsWith(DEVICE_PREFIX, StringComparison.Ordinal));

    private static bool IsOnNetworkDrive(string fullPath) =>
        fullPath.Length > 1 && fullPath[1] == Path.VolumeSeparatorChar && new DriveInfo(fullPath[..1]).DriveType == DriveType.Network;

    // A folder the system does not let this user open has no final path to give: only its drive and its form have been seen.
    private static string? FinalPathOf(string folder)
    {
        string? finalPath = null;
        using SafeFileHandle handle = CreateFile(WindowsExtendedPaths.Of(folder), 0, SHARE_ANYTHING, IntPtr.Zero, OPEN_EXISTING, FILE_FLAG_BACKUP_SEMANTICS, IntPtr.Zero);
        if(!handle.IsInvalid)
        {
            char[] buffer = new char[LONGEST_PATH];
            uint length = GetFinalPathNameByHandle(handle, buffer, (uint)buffer.Length, VOLUME_NAME_DOS);
            if(length is > 0 and < LONGEST_PATH)
                finalPath = new string(buffer, 0, (int)length);
        }
        return finalPath;
    }

    [DllImport("kernel32.dll", EntryPoint = "CreateFileW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFile(string fileName, uint desiredAccess, uint shareMode, IntPtr securityAttributes, uint creationDisposition, uint flagsAndAttributes, IntPtr templateFile);

    [DllImport("kernel32.dll", EntryPoint = "GetFinalPathNameByHandleW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern uint GetFinalPathNameByHandle(SafeFileHandle file, char[] filePath, uint filePathLength, uint flags);
}
