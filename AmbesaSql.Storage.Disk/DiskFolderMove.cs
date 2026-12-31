using AmbesaSql.Entities.Interfaces.Storage;

namespace AmbesaSql.Storage.Disk;

/// <summary>
/// Moves a folder. On one volume it is a rename. Across volumes (a mount point or a junction under the root) it copies to a
/// hidden folder next to the destination and renames that copy to the destination, which is the point of no return, before
/// deleting the source, all under a note (<see cref="DiskInterruptedMoves"/>): a crash leaves the whole folder in one place.
/// </summary>
internal static class DiskFolderMove
{
    private const int WINDOWS_ACCESS_DENIED = 5;
    private const int WINDOWS_NOT_SAME_DEVICE = 17;
    private const int UNIX_CROSS_DEVICE_LINK = 18;

    public static void Run(string rootFolder, string source, string destination)
    {
        bool acrossVolumes = false;
        TransientFileSystemRetry.Run(() =>
        {
            try
            {
                Directory.Move(source, destination);
            }
            catch(IOException moveError) when(IsAcrossVolumes(moveError, source, destination))
            {
                acrossVolumes = true;
            }
        });
        if(acrossVolumes)
            CopyAndDelete(rootFolder, source, destination);
    }

    private static void CopyAndDelete(string rootFolder, string source, string destination)
    {
        DiskInterruptedMoves.SettleIn(rootFolder);
        DiskMoveNote note = DiskMoveNote.ForFolder(source, destination);
        string lockPath = DiskInterruptedMoves.LockPathOf(rootFolder, note);
        using(IDisposable running = DiskLock.TryAcquire(lockPath, AmbesaSqlLockMode.Exclusive) ?? throw new IOException($"The move of the folder '{source}' could not take its lock."))
        {
            DiskInterruptedMoves.Write(rootFolder, note);
            CopyOrLeaveTheSourceAlone(rootFolder, source, note);
            DiskFolderFlush.Flush([Path.GetDirectoryName(note.Copy)!]);
            TransientFileSystemRetry.Run(() => Directory.Move(note.Copy, destination));
            DiskInterruptedMoves.DeleteFolder(source);
            DiskInterruptedMoves.Forget(rootFolder, note);
        }
        DiskInterruptedMoves.RemoveLockAndEmptyFolder(rootFolder, lockPath);
    }

    private static void CopyOrLeaveTheSourceAlone(string rootFolder, string source, DiskMoveNote note)
    {
        try
        {
            CopyFolder(source, note.Copy);
        }
        catch(Exception copyError) when(copyError is IOException or UnauthorizedAccessException)
        {
            DiskInterruptedMoves.DeleteFolder(note.Copy);
            DiskInterruptedMoves.Forget(rootFolder, note);
            throw;
        }
    }

    private static void CopyFolder(string source, string copy)
    {
        Directory.CreateDirectory(copy);
        foreach(string file in Directory.EnumerateFiles(source).Where(file => !DiskTemporaryFiles.IsTemporary(Path.GetFileName(file))))
        {
            string copiedFile = Path.Combine(copy, Path.GetFileName(file));
            File.Copy(file, copiedFile);
            using FileStream written = new FileStream(copiedFile, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            written.Flush(flushToDisk: true);
        }
        foreach(string folder in Directory.EnumerateDirectories(source))
            CopyFolder(folder, Path.Combine(copy, Path.GetFileName(folder)));
        DiskFolderFlush.Flush([copy]);
    }

    private static bool IsAcrossVolumes(IOException moveError, string source, string destination)
    {
        int errorCode = moveError.HResult & 0xFFFF;
        return !string.Equals(Path.GetPathRoot(source), Path.GetPathRoot(destination), StringComparison.OrdinalIgnoreCase)
            || errorCode == (OperatingSystem.IsWindows() ? WINDOWS_NOT_SAME_DEVICE : UNIX_CROSS_DEVICE_LINK)
            || (OperatingSystem.IsWindows() && errorCode == WINDOWS_ACCESS_DENIED && EmptyFolderCannotBeRenamedBetween(source, destination));
    }

    // Windows says access denied for a folder renamed across volumes, as it does for a file held open: an empty folder of its own tells them apart.
    private static bool EmptyFolderCannotBeRenamedBetween(string source, string destination)
    {
        string probeName = ".probe-" + Guid.NewGuid().ToString("N");
        string probe = source + probeName;
        string renamedProbe = destination + probeName;
        bool cannotBeRenamed = false;
        Directory.CreateDirectory(probe);
        try
        {
            Directory.Move(probe, renamedProbe);
            Directory.Delete(renamedProbe);
        }
        catch(Exception renameError) when(renameError is IOException or UnauthorizedAccessException)
        {
            cannotBeRenamed = true;
            Directory.Delete(probe);
        }
        return cannotBeRenamed;
    }
}
