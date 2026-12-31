namespace AmbesaSql.Storage.Disk.Tests;

/// <summary>A test that creates symbolic links, skipped where this user has not the privilege: on Windows, without developer mode or an elevated console.</summary>
internal sealed class SymbolicLinkFactAttribute : FactAttribute
{
    public SymbolicLinkFactAttribute()
    {
        if(!CanCreateLinks())
            Skip = "This user cannot create symbolic links.";
    }

    private static bool CanCreateLinks()
    {
        using TemporaryDiskFolder folder = new TemporaryDiskFolder();
        Directory.CreateDirectory(folder.Path);
        bool created = true;
        try
        {
            Directory.CreateSymbolicLink(Path.Combine(folder.Path, "link"), folder.Path);
        }
        catch(Exception notAllowed) when(notAllowed is IOException or UnauthorizedAccessException)
        {
            created = false;
        }
        return created;
    }
}
