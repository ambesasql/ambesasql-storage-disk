namespace AmbesaSql.Storage.Disk;

/// <summary>
/// The disk paths of the last files and the disk folders of the last folders the engine asked for. A statement goes in turns
/// between a few files, as the row it deletes and references.json, so the same file is not joined again and the files of a
/// folder, as the rows of a table read one after another, do not join its folders again. It keeps its own copy of the names,
/// in case the list given changes. Each kept entry is written whole into its slot, so a reader on another thread sees an entry
/// or another, never half of one.
/// </summary>
internal sealed class RecentDiskPaths(string rootFolder)
{
    private const int KEPT_COUNT = 4;

    private sealed record JoinedFolder(string[] FolderPath, string DiskFolder);

    private sealed record JoinedFile(string DiskFolder, string FileName, string DiskPath);

    private readonly JoinedFolder?[] KeptFolders = new JoinedFolder?[KEPT_COUNT];
    private readonly JoinedFile?[] KeptFiles = new JoinedFile?[KEPT_COUNT];
    private int NextFolderSlot;
    private int NextFileSlot;

    public string FileOf(IReadOnlyList<string> folderPath, string fileName)
    {
        string diskFolder = FolderOf(folderPath);
        JoinedFile? found = null;
        int slot = 0;
        while(found is null && slot < KEPT_COUNT)
        {
            JoinedFile? kept = KeptFiles[slot];
            if(kept is not null && ReferenceEquals(kept.DiskFolder, diskFolder) && string.Equals(kept.FileName, fileName, StringComparison.Ordinal))
                found = kept;
            slot++;
        }
        if(found is null)
        {
            found = new JoinedFile(diskFolder, fileName, Path.Combine(diskFolder, fileName));
            KeptFiles[TakeSlot(ref NextFileSlot)] = found;
        }
        return found.DiskPath;
    }

    public string FolderOf(IReadOnlyList<string> folderPath)
    {
        JoinedFolder? found = null;
        int slot = 0;
        while(found is null && slot < KEPT_COUNT)
        {
            JoinedFolder? kept = KeptFolders[slot];
            if(kept is not null && AreSame(kept.FolderPath, folderPath))
                found = kept;
            slot++;
        }
        if(found is null)
        {
            found = new JoinedFolder(folderPath.ToArray(), Path.Combine([rootFolder, .. folderPath]));
            KeptFolders[TakeSlot(ref NextFolderSlot)] = found;
        }
        return found.DiskFolder;
    }

    // Two threads may take the same slot; the index stays in range whatever the order.
    private static int TakeSlot(ref int nextSlot)
    {
        int slot = nextSlot;
        nextSlot = (slot + 1) % KEPT_COUNT;
        return slot;
    }

    private static bool AreSame(string[] kept, IReadOnlyList<string> folderPath)
    {
        bool same = kept.Length == folderPath.Count;
        int index = 0;
        while(same && index < kept.Length)
        {
            same = string.Equals(kept[index], folderPath[index], StringComparison.Ordinal);
            index++;
        }
        return same;
    }
}
