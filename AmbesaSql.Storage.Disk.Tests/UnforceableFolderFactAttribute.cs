namespace AmbesaSql.Storage.Disk.Tests;

/// <summary>
/// A test that needs a folder the disk cannot force: on Linux and macOS, one without permission to read, which can still be
/// written and crossed but not opened. Skipped on Windows, where a folder is never forced, and for root, who opens every folder.
/// </summary>
internal sealed class UnforceableFolderFactAttribute : FactAttribute
{
    public UnforceableFolderFactAttribute()
    {
        if(OperatingSystem.IsWindows())
            Skip = "On Windows a folder is never forced: the journal of NTFS keeps its entries.";
        else if(!UnforceableFolder.CanBeMade())
            Skip = "This user opens a folder without permission to read (root).";
    }
}
