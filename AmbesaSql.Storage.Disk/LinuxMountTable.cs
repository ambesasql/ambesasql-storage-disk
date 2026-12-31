using System.Globalization;

namespace AmbesaSql.Storage.Disk;

/// <summary>
/// A network folder on Linux: the mount that holds it, the longest mount point above it in the table of /proc/self/mounts and
/// the last one of them, which covers the ones before it, has the file system of a network share.
/// </summary>
internal static class LinuxMountTable
{
    private const int MOUNT_POINT_FIELD = 1;
    private const int FILE_SYSTEM_FIELD = 2;
    private const string ROOT = "/";
    private const string ESCAPE = "\\";
    private const int ESCAPE_DIGITS = 3;
    private const int OCTAL = 8;

    private static readonly HashSet<string> NetworkFileSystems = new HashSet<string>(StringComparer.Ordinal)
    {
        "nfs", "nfs4", "cifs", "smb", "smb2", "smb3", "smbfs", "ncpfs", "afs", "ceph", "glusterfs", "lustre", "davfs", "sshfs",
        "fuse.sshfs", "fuse.glusterfs", "fuse.cephfs", "fuse.davfs2", "fuse.rclone", "fuse.s3fs", "fuse.gcsfuse"
    };

    public static bool IsNetworkFolder(string resolvedFolder, string mountTable) =>
        FileSystemOf(resolvedFolder, mountTable) is string fileSystem && NetworkFileSystems.Contains(fileSystem);

    /// <summary>The file system of the mount that holds the folder, or null when no line holds it.</summary>
    public static string? FileSystemOf(string resolvedFolder, string mountTable)
    {
        string? fileSystem = null;
        int longestMountPoint = -1;
        foreach(string line in mountTable.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            string[] fields = line.Split(' ');
            if(fields.Length > FILE_SYSTEM_FIELD)
            {
                string mountPoint = Unescaped(fields[MOUNT_POINT_FIELD]);
                if(Holds(mountPoint, resolvedFolder) && mountPoint.Length >= longestMountPoint)
                {
                    longestMountPoint = mountPoint.Length;
                    fileSystem = fields[FILE_SYSTEM_FIELD];
                }
            }
        }
        return fileSystem;
    }

    private static bool Holds(string mountPoint, string folder) =>
        mountPoint == ROOT || folder == mountPoint || folder.StartsWith(mountPoint + ROOT, StringComparison.Ordinal);

    // The table writes a space, a tab, a line break or a backslash of a path as its octal code: \040.
    private static string Unescaped(string field)
    {
        string unescaped = field;
        int escape = unescaped.IndexOf(ESCAPE, StringComparison.Ordinal);
        while(escape >= 0 && escape + ESCAPE_DIGITS < unescaped.Length)
        {
            char decoded = (char)Convert.ToInt32(unescaped.Substring(escape + 1, ESCAPE_DIGITS), OCTAL);
            unescaped = string.Concat(unescaped.AsSpan(0, escape), decoded.ToString(CultureInfo.InvariantCulture), unescaped.AsSpan(escape + 1 + ESCAPE_DIGITS));
            escape = unescaped.IndexOf(ESCAPE, escape + 1, StringComparison.Ordinal);
        }
        return unescaped;
    }
}
