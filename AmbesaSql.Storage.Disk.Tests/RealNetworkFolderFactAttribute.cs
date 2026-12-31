namespace AmbesaSql.Storage.Disk.Tests;

/// <summary>
/// A test on a real network share, the one <see cref="VARIABLE"/> names, a writable folder given as a UNC path or a mapped
/// drive. Without the variable it is skipped: no machine of the repository has to have one.
/// </summary>
internal sealed class RealNetworkFolderFactAttribute : FactAttribute
{
    public const string VARIABLE = "AMBESASQL_TEST_NETWORK_FOLDER";

    public static string? Folder => Environment.GetEnvironmentVariable(VARIABLE);

    public RealNetworkFolderFactAttribute()
    {
        if(string.IsNullOrEmpty(Folder))
            Skip = $"Set {VARIABLE} to a writable folder of a network share.";
    }
}
