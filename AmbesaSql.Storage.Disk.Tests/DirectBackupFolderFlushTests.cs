using System.Runtime.Versioning;
using AmbesaSql.Entities.Interfaces.SQL;
using AmbesaSql.Entities.Sql;
using Microsoft.Extensions.DependencyInjection;

namespace AmbesaSql.Storage.Disk.Tests;

/// <summary>
/// The direct backup of the engine, which writes BACKUP on disk, forces the folder of the backup on Linux and macOS: a backup
/// is always saved with flushToDisk. Here, with the engine on the disk, as an application uses it.
/// </summary>
[UnsupportedOSPlatform("windows")]
public sealed class DirectBackupFolderFlushTests : IDisposable
{
    private readonly TemporaryDiskFolder BackupsFolder = new TemporaryDiskFolder();
    private readonly string DatabaseName = "backup_" + Guid.NewGuid().ToString("N");

    public void Dispose() => BackupsFolder.Dispose();

    [UnforceableFolderFact]
    public async Task A_backup_in_a_folder_that_cannot_be_forced_is_an_error()
    {
        string message = await BackupMessageAsync(folder => new UnforceableFolder(folder));

        Assert.Contains("could not be forced to disk", message);
    }

    [UnforceableFolderFact]
    public async Task A_backup_in_a_folder_that_can_be_forced_is_written()
    {
        string message = await BackupMessageAsync(folder =>
        {
            Directory.CreateDirectory(folder);
            return null;
        });

        Assert.Equal(string.Empty, message);
        Assert.True(File.Exists(Path.Combine(BackupsFolder.Path, "copias", "ventas.zip")));
    }

    // The error of BACKUP, or nothing when it worked, with the folder of the backup made by the test.
    private async Task<string> BackupMessageAsync(Func<string, IDisposable?> makeTheFolder)
    {
        ServiceCollection services = new ServiceCollection();
        services.AddAmbesaSql(options => options.UseDiskStorage().UseDotNetCryptography().UseDotNetRandomGenerator());
        await using ServiceProvider provider = services.BuildServiceProvider();
        IAmbesaSqlDatabases databases = provider.GetRequiredService<IAmbesaSqlDatabases>();
        await using IDatabaseSession session = await databases.OpenAsync();
        await session.ExecuteAsync($"CREATE DATABASE {DatabaseName}");
        string folder = Path.Combine(BackupsFolder.Path, "copias");
        string message = string.Empty;
        try
        {
            using IDisposable? made = makeTheFolder(folder);
            SqlStatementResult backup = (await session.ExecuteAsync($"BACKUP DATABASE {DatabaseName} TO '{Path.Combine(folder, "ventas.zip")}'"))[0];
            message = backup.Succeeded ? string.Empty : backup.Message;
        }
        finally
        {
            await session.ExecuteAsync($"DROP DATABASE {DatabaseName}");
        }
        return message;
    }
}
