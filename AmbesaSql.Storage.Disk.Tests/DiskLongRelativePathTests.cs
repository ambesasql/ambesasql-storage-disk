using System.Text;

namespace AmbesaSql.Storage.Disk.Tests;

/// <summary>
/// A root given as a short relative path whose full path passes the 260 characters of Windows: the rename of the system
/// needs the \\?\ prefix, and with LongPathsEnabled = 0, the default of Windows, it failed without it.
/// </summary>
public sealed class DiskLongRelativePathTests : IDisposable
{
    private const int FULL_ROOT_LENGTH = 270;
    private const int SEGMENT_LENGTH = 40;
    private readonly string RelativeRoot = LongRelativeRoot();
    private readonly DiskStorage Storage;

    public DiskLongRelativePathTests()
    {
        Storage = new DiskStorage(RelativeRoot);
    }

    public void Dispose()
    {
        string firstFolder = Path.GetFullPath(RelativeRoot.Split(Path.DirectorySeparatorChar)[0]);
        if(Directory.Exists(firstFolder))
            Directory.Delete(firstFolder, recursive: true);
    }

    [Fact]
    public void The_root_is_relative_and_short_but_its_full_path_passes_the_limit_of_windows()
    {
        Assert.False(Path.IsPathRooted(RelativeRoot));
        Assert.True(Path.GetFullPath(RelativeRoot).Length > 260);
    }

    [Fact]
    public async Task A_file_is_saved_and_saved_again_under_a_relative_root_whose_full_path_passes_the_limit()
    {
        await Storage.SaveFileAsync(["ventas"], "1.json", Bytes("first"), flushToDisk: true, CancellationToken.None);
        await Storage.SaveFileAsync(["ventas"], "1.json", Bytes("second"), flushToDisk: false, CancellationToken.None);

        Assert.Equal(Bytes("second"), await Storage.ReadFileAsync(["ventas"], "1.json", CancellationToken.None));
        Assert.Equal(["1.json"], Directory.EnumerateFiles(Path.GetFullPath(Path.Combine(RelativeRoot, "ventas"))).Select(Path.GetFileName));
    }

    [Fact]
    public async Task A_file_saved_from_a_stream_under_a_relative_root_whose_full_path_passes_the_limit_is_whole()
    {
        await using MemoryStream content = new MemoryStream(Bytes("from a stream"));

        await Storage.SaveFileAsync(["ventas"], "1.json", content, flushToDisk: false, CancellationToken.None);

        Assert.Equal(Bytes("from a stream"), await Storage.ReadFileAsync(["ventas"], "1.json", CancellationToken.None));
    }

    [Fact]
    public async Task A_file_is_moved_over_another_under_a_relative_root_whose_full_path_passes_the_limit()
    {
        await WriteWithDotNetAsync("ventas", "moved");
        await WriteWithDotNetAsync("copia", "replaced");

        await Storage.MoveFileAsync(["ventas"], "1.json", ["copia"], "1.json", flushToDisk: true, CancellationToken.None);

        Assert.Null(await Storage.ReadFileAsync(["ventas"], "1.json", CancellationToken.None));
        Assert.Equal(Bytes("moved"), await Storage.ReadFileAsync(["copia"], "1.json", CancellationToken.None));
    }

    // Folders under the current folder until the full path of the root has FULL_ROOT_LENGTH characters; the relative one stays short.
    private static string LongRelativeRoot()
    {
        string relativeRoot = "LongRelative-" + Guid.NewGuid().ToString("N");
        int missingLength = FULL_ROOT_LENGTH - Environment.CurrentDirectory.Length - 1 - relativeRoot.Length;
        while(missingLength > 0)
        {
            int segmentLength = Math.Min(SEGMENT_LENGTH, Math.Max(1, missingLength - 1));
            relativeRoot = Path.Combine(relativeRoot, new string('a', segmentLength));
            missingLength -= segmentLength + 1;
        }
        return relativeRoot;
    }

    // .NET puts the prefix itself: the file is there without going through the rename of the disk.
    private async Task WriteWithDotNetAsync(string folderName, string text)
    {
        string folder = Path.Combine(RelativeRoot, folderName);
        Directory.CreateDirectory(folder);
        await File.WriteAllBytesAsync(Path.Combine(folder, "1.json"), Bytes(text));
    }

    private static byte[] Bytes(string text) => Encoding.UTF8.GetBytes(text);
}
