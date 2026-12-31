using System.Text.Json;
using AmbesaSql.Entities.Interfaces.Storage;

namespace AmbesaSql.Storage.Disk;

/// <summary>
/// The notes of the moves across volumes, one file each with a lock held while its move runs, so the lock of a dead process
/// tells a crash from a move going on. A storage settles the ones left in its root when it starts and before such a move.
/// For a folder: if the destination is there the copy was whole, and only the source is left to delete; if not, the source
/// is still whole and the copy is deleted. For a file, <see cref="DiskFileCopyMove.Finish"/>. A note that cannot be read was
/// cut before anything was copied.
/// </summary>
internal static class DiskInterruptedMoves
{
    private const string ENGINE_FOLDER_NAME = ".ambesasql";
    private const string NOTES_FOLDER_NAME = ".moves";
    private const string NOTE_EXTENSION = ".json";
    private const string LOCK_EXTENSION = ".lock";

    public static string LockPathOf(string rootFolder, DiskMoveNote note) => Path.Combine(NotesFolderIn(rootFolder), note.Id + LOCK_EXTENSION);

    // The note is what finishes a move cut by a crash, so its entry in the folder is forced too.
    public static void Write(string rootFolder, DiskMoveNote note)
    {
        DiskFileAccess.Overwrite(NotePathOf(rootFolder, note.Id), JsonSerializer.SerializeToUtf8Bytes(note), flushToDisk: true);
        DiskFolderFlush.Flush([NotesFolderIn(rootFolder)]);
    }

    public static void Forget(string rootFolder, DiskMoveNote note) => File.Delete(NotePathOf(rootFolder, note.Id));

    public static void DeleteFolder(string folder)
    {
        if(Directory.Exists(folder))
            TransientFileSystemRetry.Run(() => Directory.Delete(folder, recursive: true));
    }

    public static void SettleIn(string rootFolder)
    {
        string notesFolder = NotesFolderIn(rootFolder);
        if(Directory.Exists(notesFolder))
        {
            foreach(string notePath in Directory.GetFiles(notesFolder, "*" + NOTE_EXTENSION))
                SettleUnlessRunning(rootFolder, notePath);
            RemoveEmpty(notesFolder);
        }
    }

    public static void RemoveLockAndEmptyFolder(string rootFolder, string lockPath)
    {
        File.Delete(lockPath);
        RemoveEmpty(NotesFolderIn(rootFolder));
    }

    private static void SettleUnlessRunning(string rootFolder, string notePath)
    {
        string lockPath = Path.ChangeExtension(notePath, LOCK_EXTENSION);
        using IDisposable? running = DiskLock.TryAcquire(lockPath, AmbesaSqlLockMode.Exclusive);
        if(running is not null)
        {
            if(Read(notePath) is DiskMoveNote note)
                Settle(note);
            File.Delete(notePath);
        }
    }

    private static void Settle(DiskMoveNote note)
    {
        if(note.IsFile)
            DiskFileCopyMove.Finish(note);
        else
            DeleteFolder(Directory.Exists(note.Destination) ? note.Source : note.Copy);
    }

    private static DiskMoveNote? Read(string notePath)
    {
        DiskMoveNote? note;
        try
        {
            note = JsonSerializer.Deserialize<DiskMoveNote>(File.ReadAllBytes(notePath));
        }
        catch(JsonException)
        {
            note = null;
        }
        return note;
    }

    private static void RemoveEmpty(string notesFolder)
    {
        try
        {
            foreach(string lockPath in Directory.GetFiles(notesFolder, "*" + LOCK_EXTENSION))
                File.Delete(lockPath);
            if(!Directory.EnumerateFileSystemEntries(notesFolder).Any())
                Directory.Delete(notesFolder);
        }
        catch(Exception heldByAMoveGoingOn) when(heldByAMoveGoingOn is IOException or UnauthorizedAccessException)
        {
            // The move that holds it removes what is left when it ends.
        }
    }

    private static string NotePathOf(string rootFolder, string id) => Path.Combine(NotesFolderIn(rootFolder), id + NOTE_EXTENSION);

    private static string NotesFolderIn(string rootFolder) => Path.Combine(rootFolder, ENGINE_FOLDER_NAME, NOTES_FOLDER_NAME);
}
