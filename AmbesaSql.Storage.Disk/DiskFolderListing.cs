using System.IO.Enumeration;
using AmbesaSql.Entities.Interfaces.Storage;

namespace AmbesaSql.Storage.Disk;

/// <summary>
/// Lists the files and folders of a disk folder in one pass, taking only their names and the length of each file, which the disk gives
/// with the name, without building the full path of each one: a table folder holds a file per row.
/// </summary>
internal static class DiskFolderListing
{
    private static readonly EnumerationOptions DirectChildren = new EnumerationOptions { RecurseSubdirectories = false, AttributesToSkip = 0, IgnoreInaccessible = false };

    public static AmbesaSqlFolderContent Of(string diskFolder)
    {
        List<(string Name, long Length)> files = new List<(string Name, long Length)>();
        List<string> folderNames = new List<string>();
        FileSystemEnumerable<(string Name, bool IsFolder, long Length)> entries = new FileSystemEnumerable<(string Name, bool IsFolder, long Length)>(
            diskFolder, (ref FileSystemEntry entry) => (entry.FileName.ToString(), entry.IsDirectory, entry.IsDirectory ? 0 : entry.Length), DirectChildren);
        foreach((string name, bool isFolder, long length) in entries)
        {
            if(isFolder)
                folderNames.Add(name);
            else if(!DiskTemporaryFiles.IsTemporary(name))
                files.Add((name, length));
        }
        files.Sort((first, second) => StringComparer.Ordinal.Compare(first.Name, second.Name));
        folderNames.Sort(StringComparer.Ordinal);
        return new AmbesaSqlFolderContent(files.Select(file => file.Name).ToList(), folderNames, files.Select(file => file.Length).ToList());
    }
}
