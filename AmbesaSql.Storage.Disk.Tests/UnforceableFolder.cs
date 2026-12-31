using System.Runtime.Versioning;

namespace AmbesaSql.Storage.Disk.Tests;

/// <summary>
/// A folder that can be written and crossed but not read, so opening it to force it fails: what forcing a folder does becomes
/// visible without a power loss. Disposing it gives the permission back, so its root can be deleted.
/// </summary>
[UnsupportedOSPlatform("windows")]
internal sealed class UnforceableFolder : IDisposable
{
    private const UnixFileMode WRITE_AND_CROSS = UnixFileMode.UserWrite | UnixFileMode.UserExecute;
    private const UnixFileMode READ_WRITE_AND_CROSS = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;

    public UnforceableFolder(string path)
    {
        Path = path;
        Directory.CreateDirectory(path);
        File.SetUnixFileMode(path, WRITE_AND_CROSS);
    }

    public string Path { get; }

    public void Dispose() => File.SetUnixFileMode(Path, READ_WRITE_AND_CROSS);

    public static bool CanBeMade()
    {
        using TemporaryDiskFolder root = new TemporaryDiskFolder();
        bool cannotBeRead;
        using(UnforceableFolder folder = new UnforceableFolder(System.IO.Path.Combine(root.Path, "locked")))
        {
            try
            {
                Directory.EnumerateFiles(folder.Path).ToList();
                cannotBeRead = false;
            }
            catch(UnauthorizedAccessException)
            {
                cannotBeRead = true;
            }
        }
        return cannotBeRead;
    }
}
