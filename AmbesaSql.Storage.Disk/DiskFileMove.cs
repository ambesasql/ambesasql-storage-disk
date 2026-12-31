namespace AmbesaSql.Storage.Disk;

/// <summary>
/// Moves a file over its destination with the rename of the system (<see cref="DiskFileRename"/>), creating the folder of the
/// destination only when the system says it is missing; across volumes it copies and deletes (<see cref="DiskFileCopyMove"/>).
/// With flushToDisk, the folders the move changed are forced too (<see cref="DiskFolderFlush"/>). A missing source does nothing; a
/// destination still missing once its folder was created, with the source there, is an error.
/// </summary>
internal static class DiskFileMove
{
    public static void Run(string rootFolder, string source, string destination, bool flushToDisk)
    {
        int error = RenameRetried(source, destination);
        if(DiskFileRename.IsMissing(error) && File.Exists(source))
        {
            DiskCreatedFolders.Create(Path.GetDirectoryName(destination)!);
            error = RenameRetried(source, destination);
            if(DiskFileRename.IsMissing(error) && File.Exists(source))
                throw DiskFileRename.ErrorOf(error, source, destination);
        }
        bool moved = DiskFileRename.Renamed(error);
        if(DiskFileRename.IsAcrossVolumes(error))
        {
            DiskFileCopyMove.Run(rootFolder, source, destination);
            moved = true;
        }
        if(moved && flushToDisk)
            DiskFolderFlush.Flush([Path.GetDirectoryName(destination)!, Path.GetDirectoryName(source)!]);
    }

    // A missing file or another volume is an answer; any other error is retried, as the antivirus holds a new file for a moment, and then propagates.
    private static int RenameRetried(string source, string destination)
    {
        int error = 0;
        TransientFileSystemRetry.Run(() =>
        {
            error = DiskFileRename.Rename(source, destination);
            if(!DiskFileRename.Renamed(error) && !DiskFileRename.IsMissing(error) && !DiskFileRename.IsAcrossVolumes(error))
                throw DiskFileRename.ErrorOf(error, source, destination);
        });
        return error;
    }
}
