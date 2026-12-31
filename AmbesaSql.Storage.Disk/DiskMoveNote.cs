namespace AmbesaSql.Storage.Disk;

/// <summary>
/// A move across volumes: where it comes from, where it goes and the copy that becomes the destination, and whether it moves
/// a folder or a file.
/// </summary>
internal sealed record DiskMoveNote(string Id, string Source, string Destination, string Copy, bool IsFile = false)
{
    private const string COPY_MARKER = ".moving-";

    public static DiskMoveNote ForFolder(string source, string destination) => For(source, destination, isFile: false);

    public static DiskMoveNote ForFile(string source, string destination) => For(source, destination, isFile: true);

    private static DiskMoveNote For(string source, string destination, bool isFile)
    {
        string id = Guid.NewGuid().ToString("N");
        return new DiskMoveNote(id, source, destination, destination + COPY_MARKER + id, isFile);
    }
}
