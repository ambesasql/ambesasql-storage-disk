using System.Runtime.InteropServices;

namespace AmbesaSql.Storage.Disk;

/// <summary>
/// The rename of the system, called directly: File.Move of .NET silently copies over the destination when it crosses volumes,
/// which a crash would leave half written. Windows renames with the semantics of POSIX (<see cref="DiskPosixRename"/>), which also
/// replaces a destination a read has open, or with MoveFileExW without allowing the copy where the file system has no such rename,
/// and Linux and macOS with rename of the libc; all replace the destination at once, and say so when it is on another volume.
/// </summary>
internal static class DiskFileRename
{
    private const int MOVEFILE_REPLACE_EXISTING = 1;
    private const int RENAMED = 0;
    private const int WINDOWS_FILE_NOT_FOUND = 2;
    private const int WINDOWS_PATH_NOT_FOUND = 3;
    private const int WINDOWS_ACCESS_DENIED = 5;
    private const int WINDOWS_NOT_SAME_DEVICE = 17;
    private const int UNIX_NOT_PERMITTED = 1;
    private const int UNIX_NO_SUCH_FILE = 2;
    private const int UNIX_ACCESS_DENIED = 13;
    private const int UNIX_CROSS_DEVICE_LINK = 18;

    [DllImport("kernel32.dll", EntryPoint = "MoveFileExW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool MoveFileEx(string existingFileName, string newFileName, int flags);

    [DllImport("libc", EntryPoint = "rename", SetLastError = true)]
    private static extern int UnixRename(string oldPath, string newPath);

    /// <summary>The error of the system, or 0 when the file was renamed over the destination.</summary>
    public static int Rename(string source, string destination)
    {
        int error = RENAMED;
        if(OperatingSystem.IsWindows())
        {
            string extendedSource = WindowsExtendedPaths.Of(source);
            string extendedDestination = WindowsExtendedPaths.Of(destination);
            error = DiskPosixRename.Rename(extendedSource, extendedDestination);
            if(error == DiskPosixRename.NOT_SUPPORTED)
                error = MoveFileEx(extendedSource, extendedDestination, MOVEFILE_REPLACE_EXISTING) ? RENAMED : Marshal.GetLastPInvokeError();
        }
        else if(UnixRename(source, destination) != 0)
        {
            error = Marshal.GetLastPInvokeError();
        }
        return error;
    }

    public static bool Renamed(int error) => error == RENAMED;

    /// <summary>The source, or a folder of the source or of the destination, is missing.</summary>
    public static bool IsMissing(int error) => OperatingSystem.IsWindows() ? error is WINDOWS_FILE_NOT_FOUND or WINDOWS_PATH_NOT_FOUND : error == UNIX_NO_SUCH_FILE;

    public static bool IsAcrossVolumes(int error) => error == (OperatingSystem.IsWindows() ? WINDOWS_NOT_SAME_DEVICE : UNIX_CROSS_DEVICE_LINK);

    public static Exception ErrorOf(int error, string source, string destination)
    {
        string message = $"The file '{source}' could not be moved to '{destination}': {Marshal.GetPInvokeErrorMessage(error)}";
        bool accessDenied = OperatingSystem.IsWindows() ? error == WINDOWS_ACCESS_DENIED : error is UNIX_ACCESS_DENIED or UNIX_NOT_PERMITTED;
        return accessDenied ? new UnauthorizedAccessException(message) : new IOException(message, OperatingSystem.IsWindows() ? unchecked((int)0x80070000) | error : error);
    }
}
