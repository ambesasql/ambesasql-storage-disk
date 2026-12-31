using System.Runtime.Versioning;
using System.Text;

namespace AmbesaSql.Storage.Disk.Tests;

/// <summary>
/// The folders the disk forces with flushToDisk on Linux and macOS. Without a power loss, what shows it is a folder that cannot
/// be opened to force it (<see cref="UnforceableFolder"/>): forcing it is an error, and not forcing it lets the operation pass.
/// </summary>
[UnsupportedOSPlatform("windows")]
public sealed class DiskFolderFlushTests : IDisposable
{
    private readonly TemporaryDiskFolder RootFolder = new TemporaryDiskFolder();
    private readonly DiskStorage Storage;

    public DiskFolderFlushTests()
    {
        Storage = new DiskStorage(RootFolder.Path);
    }

    public void Dispose() => RootFolder.Dispose();

    [UnforceableFolderFact]
    public async Task Saving_with_flushToDisk_forces_the_folder_of_the_file()
    {
        using UnforceableFolder locked = new UnforceableFolder(Path.Combine(RootFolder.Path, "ventas"));

        await Assert.ThrowsAsync<IOException>(() => Storage.SaveFileAsync(["ventas"], "1.json", Bytes("{}"), flushToDisk: true, CancellationToken.None));
    }

    [UnforceableFolderFact]
    public async Task Saving_without_flushToDisk_forces_no_folder()
    {
        using UnforceableFolder locked = new UnforceableFolder(Path.Combine(RootFolder.Path, "ventas"));

        await Storage.SaveFileAsync(["ventas"], "1.json", Bytes("{}"), flushToDisk: false, CancellationToken.None);

        Assert.Equal("{}", await ReadAsync("ventas", "1.json"));
    }

    [UnforceableFolderFact]
    public async Task Saving_with_flushToDisk_in_a_folder_it_creates_forces_the_folder_above()
    {
        using UnforceableFolder locked = new UnforceableFolder(Path.Combine(RootFolder.Path, "ventas"));

        await Assert.ThrowsAsync<IOException>(() => Storage.SaveFileAsync(["ventas", "Clientes"], "1.json", Bytes("{}"), flushToDisk: true, CancellationToken.None));
    }

    [UnforceableFolderFact]
    public async Task Saving_with_flushToDisk_in_a_folder_that_existed_leaves_the_folder_above_alone()
    {
        Directory.CreateDirectory(Path.Combine(RootFolder.Path, "ventas", "Clientes"));
        using UnforceableFolder locked = new UnforceableFolder(Path.Combine(RootFolder.Path, "ventas"));

        await Storage.SaveFileAsync(["ventas", "Clientes"], "1.json", Bytes("{}"), flushToDisk: true, CancellationToken.None);

        Assert.Equal("{}", await ReadAsync("ventas", "Clientes", "1.json"));
    }

    [UnforceableFolderFact]
    public async Task Moving_a_folder_with_flushToDisk_forces_the_folder_of_the_destination()
    {
        await Storage.SaveFileAsync(["ventas", "Clientes"], "1.json", Bytes("{}"), flushToDisk: false, CancellationToken.None);
        using UnforceableFolder locked = new UnforceableFolder(Path.Combine(RootFolder.Path, "ventas", ".trash"));

        await Assert.ThrowsAsync<IOException>(() => Storage.MoveFolderAsync(["ventas", "Clientes"], ["ventas", ".trash", "clientes-1"], flushToDisk: true, CancellationToken.None));
    }

    [UnforceableFolderFact]
    public async Task Moving_a_folder_with_flushToDisk_forces_the_folder_of_the_source()
    {
        await Storage.SaveFileAsync(["ventas", "Clientes"], "1.json", Bytes("{}"), flushToDisk: false, CancellationToken.None);
        Directory.CreateDirectory(Path.Combine(RootFolder.Path, "archivo"));
        using UnforceableFolder locked = new UnforceableFolder(Path.Combine(RootFolder.Path, "ventas"));

        await Assert.ThrowsAsync<IOException>(() => Storage.MoveFolderAsync(["ventas", "Clientes"], ["archivo", "clientes"], flushToDisk: true, CancellationToken.None));
    }

    [UnforceableFolderFact]
    public async Task Moving_a_folder_without_flushToDisk_forces_no_folder()
    {
        await Storage.SaveFileAsync(["ventas", "Clientes"], "1.json", Bytes("{}"), flushToDisk: false, CancellationToken.None);
        using UnforceableFolder locked = new UnforceableFolder(Path.Combine(RootFolder.Path, "ventas", ".trash"));

        await Storage.MoveFolderAsync(["ventas", "Clientes"], ["ventas", ".trash", "clientes-1"], flushToDisk: false, CancellationToken.None);

        Assert.Equal("{}", await ReadAsync("ventas", ".trash", "clientes-1", "1.json"));
    }

    [UnforceableFolderFact]
    public async Task Forcing_a_folder_that_cannot_be_forced_is_an_error()
    {
        using UnforceableFolder locked = new UnforceableFolder(Path.Combine(RootFolder.Path, "ventas"));

        await Assert.ThrowsAsync<IOException>(() => Storage.FlushFolderAsync(["ventas"], CancellationToken.None));
    }

    [UnforceableFolderFact]
    public async Task Forcing_a_folder_the_disk_created_by_overwriting_forces_the_folder_above_once()
    {
        using UnforceableFolder locked = new UnforceableFolder(Path.Combine(RootFolder.Path, "ventas"));
        await Storage.OverwriteFileAsync(["ventas", "Data"], "1.json", Bytes("{}"), flushToDisk: true, CancellationToken.None);

        await Assert.ThrowsAsync<IOException>(() => Storage.FlushFolderAsync(["ventas", "Data"], CancellationToken.None));
    }

    [UnforceableFolderFact]
    public async Task Forcing_a_missing_folder_forces_the_first_one_above_that_exists()
    {
        using UnforceableFolder locked = new UnforceableFolder(Path.Combine(RootFolder.Path, "ventas"));

        await Assert.ThrowsAsync<IOException>(() => Storage.FlushFolderAsync(["ventas", "Data", "orders"], CancellationToken.None));
    }

    private Task<string> ReadAsync(params string[] parts) => File.ReadAllTextAsync(Path.Combine([RootFolder.Path, .. parts]));

    private static byte[] Bytes(string text) => Encoding.UTF8.GetBytes(text);
}
