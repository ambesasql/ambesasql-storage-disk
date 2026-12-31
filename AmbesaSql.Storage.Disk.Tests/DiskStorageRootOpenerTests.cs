using System.Text;
using Microsoft.Extensions.DependencyInjection;

namespace AmbesaSql.Storage.Disk.Tests;

/// <summary>A storage opened for a database outside the root has the folder above it as root, a folder that may belong to the user.</summary>
public sealed class DiskStorageRootOpenerTests : IDisposable
{
    private const string TEMPORARY_OF_A_DEAD_PROCESS = "1.json.tmp-999999-1-0123456789abcdef";

    private readonly TemporaryDiskFolder UserFolder = new TemporaryDiskFolder();

    public void Dispose() => UserFolder.Dispose();

    [Fact]
    public async Task Its_root_is_the_folder_above_the_database()
    {
        IAmbesaSqlStorage storage = new DiskStorage(Path.Combine(UserFolder.Path, "Databases")).OpenRootOf(Path.Combine(UserFolder.Path, "ventas"));

        await storage.SaveFileAsync(["ventas"], "database.json", Encoding.UTF8.GetBytes("{}"), flushToDisk: false, CancellationToken.None);

        Assert.True(File.Exists(Path.Combine(UserFolder.Path, "ventas", "database.json")));
    }

    [Fact]
    public async Task It_sweeps_the_folder_of_the_database_and_never_what_is_next_to_it()
    {
        string databaseFolder = Path.Combine(UserFolder.Path, "ventas");
        string otherFolder = Path.Combine(UserFolder.Path, "fotos");
        Directory.CreateDirectory(databaseFolder);
        Directory.CreateDirectory(otherFolder);
        string ownTemporary = Path.Combine(databaseFolder, TEMPORARY_OF_A_DEAD_PROCESS);
        string foreignTemporary = Path.Combine(otherFolder, TEMPORARY_OF_A_DEAD_PROCESS);
        string foreignTemporaryAbove = Path.Combine(UserFolder.Path, TEMPORARY_OF_A_DEAD_PROCESS);
        File.WriteAllText(ownTemporary, "{}");
        File.WriteAllText(foreignTemporary, "of the user");
        File.WriteAllText(foreignTemporaryAbove, "of the user");

        new DiskStorage(Path.Combine(UserFolder.Path, "Databases")).OpenRootOf(databaseFolder);

        DateTime limit = DateTime.UtcNow.AddSeconds(10);
        while(File.Exists(ownTemporary) && DateTime.UtcNow < limit)
            await Task.Delay(10);
        Assert.False(File.Exists(ownTemporary));
        Assert.True(File.Exists(foreignTemporary));
        Assert.True(File.Exists(foreignTemporaryAbove));
    }

    [Fact]
    public void UseDiskStorage_offers_the_opener_with_the_same_instance()
    {
        ServiceCollection services = new ServiceCollection();
        services.AddAmbesaSql(options => options.UseDiskStorage().UseDotNetCryptography().UseDotNetRandomGenerator());
        using ServiceProvider provider = services.BuildServiceProvider();

        Assert.Same(provider.GetRequiredService<DiskStorage>(), provider.GetRequiredService<IAmbesaSqlStorageRootOpener>());
    }
}
