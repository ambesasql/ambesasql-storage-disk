using System.Diagnostics;
using System.Text;

namespace AmbesaSql.Storage.Disk.Tests;

/// <summary>
/// A move the system keeps answering as missing although the source is there and the folder of the destination was created:
/// a junction of the destination that leads to a deleted folder, which Directory.Exists takes for existing, needs no privilege to make.
/// Before, the move did nothing and said nothing.
/// </summary>
public sealed class DiskFileMoveThatCannotRenameTests : IDisposable
{
    private readonly TemporaryDiskFolder RootFolder = new TemporaryDiskFolder();
    private readonly DiskStorage Storage;

    public DiskFileMoveThatCannotRenameTests()
    {
        Storage = new DiskStorage(RootFolder.Path);
    }

    public void Dispose() => RootFolder.Dispose();

    [Fact]
    public async Task A_move_whose_destination_is_still_missing_after_creating_its_folder_fails_and_leaves_the_source()
    {
        if(OperatingSystem.IsWindows())
        {
            await Storage.SaveFileAsync(["ventas"], "1.json", Encoding.UTF8.GetBytes("kept"), flushToDisk: false, CancellationToken.None);
            string deletedFolder = Path.Combine(RootFolder.Path, "deleted");
            Directory.CreateDirectory(deletedFolder);
            CreateJunction(Path.Combine(RootFolder.Path, "copia"), deletedFolder);
            Directory.Delete(deletedFolder);

            await Assert.ThrowsAsync<IOException>(() => Storage.MoveFileAsync(["ventas"], "1.json", ["copia"], "1.json", flushToDisk: false, CancellationToken.None));

            Assert.Equal(Encoding.UTF8.GetBytes("kept"), await Storage.ReadFileAsync(["ventas"], "1.json", CancellationToken.None));
        }
    }

    private static void CreateJunction(string junction, string target)
    {
        using Process mklink = Process.Start(new ProcessStartInfo("cmd.exe", ["/c", "mklink", "/J", junction, target]) { UseShellExecute = false, RedirectStandardOutput = true })!;
        mklink.WaitForExit();
        Assert.Equal(0, mklink.ExitCode);
    }
}
