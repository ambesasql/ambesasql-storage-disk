using AmbesaSql.Entities.Interfaces.Storage;

namespace AmbesaSql.Storage.Disk;

/// <summary>
/// A lock of the disk is a file held open with the sharing mode of the system: shared, others may read or delete it (so
/// the folder of a database can be deleted while a process uses it); exclusive, nobody else may open it. The system
/// releases it when the process dies. Not reliable on network shares, so the engine keeps no database on one.
/// </summary>
internal static class DiskLock
{
    public static IDisposable? TryAcquire(string lockFilePath, AmbesaSqlLockMode mode)
    {
        FileAccess access = mode == AmbesaSqlLockMode.Exclusive ? FileAccess.ReadWrite : FileAccess.Read;
        FileShare share = mode == AmbesaSqlLockMode.Exclusive ? FileShare.None : FileShare.Read | FileShare.Delete;
        IDisposable? lockFile;
        try
        {
            lockFile = MissingFolderCreator.Open(lockFilePath, () => new FileStream(lockFilePath, FileMode.OpenOrCreate, access, share));
        }
        catch(Exception heldOrBeingDeleted) when(heldOrBeingDeleted is IOException or UnauthorizedAccessException)
        {
            lockFile = null;
        }
        return lockFile;
    }
}
