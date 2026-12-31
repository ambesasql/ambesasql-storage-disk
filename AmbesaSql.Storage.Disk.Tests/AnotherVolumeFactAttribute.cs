namespace AmbesaSql.Storage.Disk.Tests;

/// <summary>A test that moves a folder to another volume through a junction, skipped on a machine with one volume or without junctions.</summary>
internal sealed class AnotherVolumeFactAttribute : FactAttribute
{
    public AnotherVolumeFactAttribute()
    {
        if(!OperatingSystem.IsWindows() || RootOfAnotherVolume() is null)
            Skip = "It needs a second fixed volume and junctions.";
    }

    public static string? RootOfAnotherVolume()
    {
        string temporaryRoot = Path.GetPathRoot(Path.GetTempPath())!;
        return DriveInfo.GetDrives()
            .Where(drive => drive.DriveType == DriveType.Fixed && drive.IsReady && !string.Equals(drive.Name, temporaryRoot, StringComparison.OrdinalIgnoreCase))
            .Select(drive => drive.Name)
            .FirstOrDefault();
    }
}
