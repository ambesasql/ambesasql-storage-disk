using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace AmbesaSql.Storage.Disk;

/// <summary>
/// The rename of Windows with the semantics of POSIX (SetFileInformationByHandle with FileRenameInfoEx, Windows 10 1809 and later):
/// it replaces a destination that a read has open, as Linux and macOS do, and the read goes on with the file it opened.
/// MoveFileExW refuses such a destination. A file system that does not know it (FAT) answers so, and the caller renames as before.
/// </summary>
internal static unsafe class DiskPosixRename
{
    public const int NOT_SUPPORTED = -1;
    private const int RENAMED = 0;
    private const uint DELETE = 0x00010000;
    private const uint SYNCHRONIZE = 0x00100000;
    private const uint SHARE_EVERYTHING = 0x7;
    private const uint OPEN_EXISTING = 3;
    private const int FILE_RENAME_INFO_EX = 22;
    private const uint REPLACE_IF_EXISTS = 0x1;
    private const uint POSIX_SEMANTICS = 0x2;
    private const int WINDOWS_INVALID_FUNCTION = 1;
    private const int WINDOWS_NOT_SUPPORTED = 50;
    private const int WINDOWS_INVALID_PARAMETER = 87;

    [DllImport("kernel32.dll", EntryPoint = "CreateFileW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFile(string fileName, uint desiredAccess, uint shareMode, IntPtr securityAttributes, uint creationDisposition, uint flags, IntPtr template);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetFileInformationByHandle(SafeFileHandle file, int informationClass, IntPtr information, int size);

    /// <summary>The error of the system, 0 when renamed over the destination, or <see cref="NOT_SUPPORTED"/> when the file system has no such rename.</summary>
    public static int Rename(string source, string destination)
    {
        int error;
        using SafeFileHandle file = CreateFile(source, DELETE | SYNCHRONIZE, SHARE_EVERYTHING, IntPtr.Zero, OPEN_EXISTING, 0, IntPtr.Zero);
        if(file.IsInvalid)
            error = Marshal.GetLastPInvokeError();
        else
            error = RenameOpened(file, destination);
        return error;
    }

    // FILE_RENAME_INFO: the flags (a DWORD in a union with a BOOLEAN), the root directory (a handle, aligned to its size), the length of
    // the name in bytes and the name, ending with a NUL.
    private static int RenameOpened(SafeFileHandle file, string destination)
    {
        int nameOffset = 2 * IntPtr.Size + sizeof(uint);
        int nameBytes = destination.Length * sizeof(char);
        int size = nameOffset + nameBytes + sizeof(char);
        IntPtr information = Marshal.AllocHGlobal(size);
        int error = RENAMED;
        try
        {
            new Span<byte>((void*)information, size).Clear();
            Marshal.WriteInt32(information, (int)(REPLACE_IF_EXISTS | POSIX_SEMANTICS));
            Marshal.WriteInt32(information, nameOffset - sizeof(uint), nameBytes);
            Marshal.Copy(destination.ToCharArray(), 0, information + nameOffset, destination.Length);
            if(!SetFileInformationByHandle(file, FILE_RENAME_INFO_EX, information, size))
                error = Marshal.GetLastPInvokeError();
        }
        finally
        {
            Marshal.FreeHGlobal(information);
        }
        return error is WINDOWS_INVALID_FUNCTION or WINDOWS_NOT_SUPPORTED or WINDOWS_INVALID_PARAMETER ? NOT_SUPPORTED : error;
    }
}
