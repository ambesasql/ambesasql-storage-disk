namespace AmbesaSql.Storage.Disk.Tests;

/// <summary>A folder of its own under the temporary folder of the system, deleted with everything inside when disposed.</summary>
internal sealed class TemporaryDiskFolder : IDisposable
{
    public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "AmbesaSqlDiskStorage_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if(Directory.Exists(Path))
            Directory.Delete(Path, recursive: true);
    }
}
