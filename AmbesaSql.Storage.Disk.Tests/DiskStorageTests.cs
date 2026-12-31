using System.Text;
using Microsoft.Extensions.DependencyInjection;

namespace AmbesaSql.Storage.Disk.Tests;

public sealed class DiskStorageTests : IDisposable
{
    private readonly TemporaryDiskFolder RootFolder = new TemporaryDiskFolder();
    private readonly DiskStorage Storage;

    public DiskStorageTests()
    {
        Storage = new DiskStorage(RootFolder.Path);
    }

    public void Dispose() => RootFolder.Dispose();

    [Fact]
    public async Task A_saved_file_is_on_disk_under_its_folders_without_temporary_files_left()
    {
        await Storage.SaveFileAsync(["ventas", "Clientes"], "1.json", Bytes("{}"), flushToDisk: true, CancellationToken.None);

        string diskFolder = Path.Combine(RootFolder.Path, "ventas", "Clientes");
        Assert.Equal(["1.json"], Directory.EnumerateFiles(diskFolder).Select(Path.GetFileName));
        Assert.Equal("{}", await File.ReadAllTextAsync(Path.Combine(diskFolder, "1.json")));
    }

    [Fact]
    public async Task A_file_open_for_a_read_is_replaced_by_a_save_without_waiting_and_the_read_keeps_what_it_opened()
    {
        await Storage.SaveFileAsync(["ventas"], "1.json", Bytes("before"), flushToDisk: false, CancellationToken.None);
        await using Stream opened = (await Storage.OpenFileAsync(["ventas"], "1.json", CancellationToken.None))!;

        await Storage.SaveFileAsync(["ventas"], "1.json", Bytes("after"), flushToDisk: false, CancellationToken.None).WaitAsync(TimeSpan.FromMilliseconds(400));

        Assert.Equal("before", await new StreamReader(opened).ReadToEndAsync());
        Assert.Equal(Bytes("after"), await Storage.ReadFileAsync(["ventas"], "1.json", CancellationToken.None));
    }

    [Fact]
    public async Task Listing_hides_the_temporary_files_of_a_save_cut_halfway()
    {
        await Storage.SaveFileAsync(["ventas"], "a.json", Bytes("a"), flushToDisk: false, CancellationToken.None);
        await File.WriteAllTextAsync(Path.Combine(RootFolder.Path, "ventas", "b.json.tmp-abc"), "half");

        AmbesaSqlFolderContent content = await Storage.ListFolderAsync(["ventas"], CancellationToken.None);

        Assert.Equal(["a.json"], content.FileNames);
    }

    [Fact]
    public async Task A_save_whose_stream_fails_keeps_the_old_file_and_leaves_no_temporary_file()
    {
        await Storage.SaveFileAsync(["ventas"], "1.blob", Bytes("old"), flushToDisk: false, CancellationToken.None);

        await Assert.ThrowsAsync<IOException>(() => Storage.SaveFileAsync(["ventas"], "1.blob", new FailingStream(), flushToDisk: false, CancellationToken.None));

        string diskFolder = Path.Combine(RootFolder.Path, "ventas");
        Assert.Equal(["1.blob"], Directory.EnumerateFiles(diskFolder).Select(Path.GetFileName));
        Assert.Equal("old", await File.ReadAllTextAsync(Path.Combine(diskFolder, "1.blob")));
    }

    [Fact]
    public async Task A_new_storage_deletes_the_temporary_files_of_dead_processes_and_keeps_the_ones_of_this_process()
    {
        string diskFolder = Path.Combine(RootFolder.Path, "ventas", "Clientes");
        Directory.CreateDirectory(diskFolder);
        string ofADeadProcess = Path.Combine(diskFolder, "1.json.tmp-1-0-" + Guid.NewGuid().ToString("N"));
        string ofThisProcess = Path.Combine(diskFolder, "2.json.tmp-" + OwnerOfThisProcess() + "-" + Guid.NewGuid().ToString("N"));
        await File.WriteAllTextAsync(ofADeadProcess, "half");
        await File.WriteAllTextAsync(ofThisProcess, "being saved");

        _ = new DiskStorage(RootFolder.Path);
        DateTime until = DateTime.UtcNow.AddSeconds(10);
        while(File.Exists(ofADeadProcess) && DateTime.UtcNow < until)
            await Task.Delay(20);

        Assert.False(File.Exists(ofADeadProcess));
        Assert.True(File.Exists(ofThisProcess));
    }

    [Fact]
    public async Task The_public_constructor_saves_in_Databases_next_to_the_executable()
    {
        string folder = "storage_" + Guid.NewGuid().ToString("N");
        DiskStorage storageNextToTheExecutable = new DiskStorage();
        try
        {
            await storageNextToTheExecutable.SaveFileAsync([folder], "a.json", Bytes("a"), flushToDisk: false, CancellationToken.None);

            Assert.True(File.Exists(Path.Combine(AppContext.BaseDirectory, "Databases", folder, "a.json")));
        }
        finally
        {
            await storageNextToTheExecutable.DeleteFolderAsync([folder], CancellationToken.None);
        }
    }

    [Fact]
    public void UseDiskStorage_registers_one_instance_for_the_fourteen_interfaces()
    {
        ServiceCollection services = new ServiceCollection();
        services.AddAmbesaSql(options => options.UseDiskStorage().UseDotNetCryptography().UseDotNetRandomGenerator());
        using ServiceProvider provider = services.BuildServiceProvider();

        DiskStorage storage = provider.GetRequiredService<DiskStorage>();

        Assert.Same(storage, provider.GetRequiredService<IAmbesaSqlFileSaver>());
        Assert.Same(storage, provider.GetRequiredService<IAmbesaSqlFileOverwriter>());
        Assert.Same(storage, provider.GetRequiredService<IAmbesaSqlFileReader>());
        Assert.Same(storage, provider.GetRequiredService<IAmbesaSqlFileRangeReader>());
        Assert.Same(storage, provider.GetRequiredService<IAmbesaSqlFileOpener>());
        Assert.Same(storage, provider.GetRequiredService<IAmbesaSqlFileLengthReader>());
        Assert.Same(storage, provider.GetRequiredService<IAmbesaSqlAppendFileOpener>());
        Assert.Same(storage, provider.GetRequiredService<IAmbesaSqlFileMover>());
        Assert.Same(storage, provider.GetRequiredService<IAmbesaSqlFileDeleter>());
        Assert.Same(storage, provider.GetRequiredService<IAmbesaSqlFolderLister>());
        Assert.Same(storage, provider.GetRequiredService<IAmbesaSqlFolderDeleter>());
        Assert.Same(storage, provider.GetRequiredService<IAmbesaSqlFolderMover>());
        Assert.Same(storage, provider.GetRequiredService<IAmbesaSqlFolderFlusher>());
        Assert.Same(storage, provider.GetRequiredService<IAmbesaSqlLockAcquirer>());
    }

    private static byte[] Bytes(string text) => Encoding.UTF8.GetBytes(text);

    /// <summary>The owner a temporary file of this process carries in its name on disk: its id and the ticks of its start in UTC.</summary>
    private static string OwnerOfThisProcess()
    {
        using System.Diagnostics.Process process = System.Diagnostics.Process.GetCurrentProcess();
        return process.Id.ToString(System.Globalization.CultureInfo.InvariantCulture) + "-" + process.StartTime.ToUniversalTime().Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }
}
