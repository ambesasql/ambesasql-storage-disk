namespace AmbesaSql.Storage.Disk;

// Writes to a temporary file and renames it over the target, so a crash never leaves a half
// written file: the target holds either its old or its new content. With flushToDisk the
// temporary file is forced to disk first and, on Linux and macOS, its folder after the rename (with the folders the disk created
// above it), which also survives a power loss but costs an fsync of each.
// When writing fails (the stream of the content throws, or the task is cancelled) the temporary
// file is removed and the target is left as it was. A read that has the target open goes on with
// what it opened.
internal static class AtomicFile
{
    public static Task WriteAllBytesAsync(string filePath, ReadOnlyMemory<byte> bytes, bool flushToDisk, CancellationToken cancellationToken) =>
        WriteThroughTemporaryFileAsync(filePath, temporaryFile => temporaryFile.WriteAsync(bytes, cancellationToken).AsTask(), flushToDisk);

    public static Task WriteFromStreamAsync(string filePath, Stream content, bool flushToDisk, CancellationToken cancellationToken) =>
        WriteThroughTemporaryFileAsync(filePath, temporaryFile => content.CopyToAsync(temporaryFile, cancellationToken), flushToDisk);

    private static async Task WriteThroughTemporaryFileAsync(string filePath, Func<FileStream, Task> writeContent, bool flushToDisk)
    {
        string temporaryPath = DiskTemporaryFiles.NewPathFor(filePath);
        try
        {
            await using(FileStream temporaryFile = MissingFolderCreator.Open(temporaryPath, () => new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None)))
            {
                await writeContent(temporaryFile);
                temporaryFile.Flush(flushToDisk);
            }
        }
        catch
        {
            if(File.Exists(temporaryPath))
                File.Delete(temporaryPath);
            throw;
        }
        TransientFileSystemRetry.Run(() => RenameOver(temporaryPath, filePath));
        if(flushToDisk)
            DiskFolderFlush.Flush([Path.GetDirectoryName(filePath)!]);
    }

    // The rename of DiskFileRename, as a move: on Windows File.Move refuses a target a read without a lock has open.
    private static void RenameOver(string temporaryPath, string filePath)
    {
        int error = DiskFileRename.Rename(temporaryPath, filePath);
        if(!DiskFileRename.Renamed(error))
            throw DiskFileRename.ErrorOf(error, temporaryPath, filePath);
    }
}
