using AmbesaSql.Entities.Interfaces.Storage;

namespace AmbesaSql.Storage.Disk;

/// <summary>
/// Moves a file to another volume (a mount point or a junction under the root) all or nothing, under a note
/// (<see cref="DiskInterruptedMoves"/>) written before copying: the copy goes to a temporary file next to the destination,
/// which becomes the copy of the note once it is whole; then the source is deleted and the copy is renamed over the
/// destination. A note that finds its copy finishes forward; without the copy, the destination never changed and the source
/// is whole.
/// </summary>
internal static class DiskFileCopyMove
{
    public static void Run(string rootFolder, string source, string destination)
    {
        DiskInterruptedMoves.SettleIn(rootFolder);
        DiskMoveNote note = DiskMoveNote.ForFile(source, destination);
        string lockPath = DiskInterruptedMoves.LockPathOf(rootFolder, note);
        using(IDisposable running = DiskLock.TryAcquire(lockPath, AmbesaSqlLockMode.Exclusive) ?? throw new IOException($"The move of the file '{source}' could not take its lock."))
        {
            DiskInterruptedMoves.Write(rootFolder, note);
            CopyOrLeaveTheSourceAlone(rootFolder, note);
            Finish(note);
            DiskInterruptedMoves.Forget(rootFolder, note);
        }
        DiskInterruptedMoves.RemoveLockAndEmptyFolder(rootFolder, lockPath);
    }

    /// <summary>With the whole copy there, deletes the source and puts the copy in place of the destination; without it, nothing changed.</summary>
    public static void Finish(DiskMoveNote note)
    {
        if(File.Exists(note.Copy))
        {
            if(File.Exists(note.Source))
                TransientFileSystemRetry.Run(() => File.Delete(note.Source));
            TransientFileSystemRetry.Run(() => File.Move(note.Copy, note.Destination, overwrite: true));
        }
    }

    private static void CopyOrLeaveTheSourceAlone(string rootFolder, DiskMoveNote note)
    {
        string temporary = DiskTemporaryFiles.NewPathFor(note.Copy);
        try
        {
            File.Copy(note.Source, temporary);
            using(FileStream written = new FileStream(temporary, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                written.Flush(flushToDisk: true);
            TransientFileSystemRetry.Run(() => File.Move(temporary, note.Copy));
            DiskFolderFlush.Flush([Path.GetDirectoryName(note.Copy)!]);
        }
        catch(Exception copyError) when(copyError is IOException or UnauthorizedAccessException)
        {
            if(File.Exists(temporary))
                File.Delete(temporary);
            DiskInterruptedMoves.Forget(rootFolder, note);
            throw;
        }
    }
}
