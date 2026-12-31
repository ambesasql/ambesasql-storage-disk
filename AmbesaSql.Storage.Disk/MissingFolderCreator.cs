namespace AmbesaSql.Storage.Disk;

/// <summary>
/// Opens a file to write and creates its folder only when the system says it is missing: making sure of the folder before
/// every write costs as much as reading the file system, while the folder almost always exists. The file is created if it
/// does not exist, so a missing file is always a missing folder.
/// </summary>
internal static class MissingFolderCreator
{
    public static FileStream Open(string filePath, Func<FileStream> openFile)
    {
        FileStream file;
        try
        {
            file = openFile();
        }
        // Outside Windows .NET says that the file is missing, not the folder, when another thread creates the folder in between.
        catch(Exception missing) when(missing is DirectoryNotFoundException or FileNotFoundException)
        {
            DiskCreatedFolders.Create(Path.GetDirectoryName(filePath)!);
            file = openFile();
        }
        return file;
    }
}
