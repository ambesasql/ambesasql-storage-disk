using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace AmbesaSql.Storage.Disk.Tests;

/// <summary>
/// A read that crosses a save over its file. On Windows a rename over a file leaves, now and then, a moment without the
/// file and with only the temporary file of the save in its folder: these tests build that moment by hand, so they do not
/// depend on luck.
/// </summary>
public sealed class DiskReadWhileSavedOverTests : IDisposable
{
    private const string FILE_NAME = "1.json";
    private const string NEW_CONTENT = "after";
    private static readonly TimeSpan RenameDelay = TimeSpan.FromMilliseconds(200);
    private static readonly TimeSpan NoWait = TimeSpan.FromMilliseconds(250);
    private readonly TemporaryDiskFolder RootFolder = new TemporaryDiskFolder();
    private readonly DiskStorage Storage;
    private readonly string DiskFolder;

    public DiskReadWhileSavedOverTests()
    {
        Storage = new DiskStorage(RootFolder.Path);
        DiskFolder = Path.Combine(RootFolder.Path, "ventas");
        Directory.CreateDirectory(DiskFolder);
    }

    public void Dispose() => RootFolder.Dispose();

    public static TheoryData<string> Reads => ["whole", "stream", "ranges", "open", "length"];

    [WindowsTheory]
    [MemberData(nameof(Reads))]
    public async Task A_read_while_the_file_is_missing_and_its_save_is_renaming_its_temporary_file_waits_and_reads_the_new_content(string read)
    {
        string temporaryFile = await TemporaryFileOfAsync(OwnerOfThisProcess());
        Task renaming = Task.Run(async () =>
        {
            await Task.Delay(RenameDelay);
            File.Move(temporaryFile, Path.Combine(DiskFolder, FILE_NAME));
        });

        string? content = await ReadAsync(read);
        await renaming;

        Assert.Equal(read == "length" ? NEW_CONTENT.Length.ToString(CultureInfo.InvariantCulture) : NEW_CONTENT, content);
    }

    [Theory]
    [MemberData(nameof(Reads))]
    public async Task A_read_of_a_missing_file_with_a_temporary_file_of_a_dead_process_gives_null_without_waiting(string read)
    {
        await TemporaryFileOfAsync("1-0");
        Stopwatch clock = Stopwatch.StartNew();

        string? content = await ReadAsync(read);

        Assert.Null(content);
        Assert.True(clock.Elapsed < NoWait, $"It waited {clock.Elapsed.TotalMilliseconds} ms.");
    }

    [Theory]
    [MemberData(nameof(Reads))]
    public async Task A_read_of_a_file_deleted_while_nothing_saves_it_gives_null_without_waiting(string read)
    {
        await File.WriteAllTextAsync(Path.Combine(DiskFolder, FILE_NAME), "before");
        File.Delete(Path.Combine(DiskFolder, FILE_NAME));
        Stopwatch clock = Stopwatch.StartNew();

        string? content = await ReadAsync(read);

        Assert.Null(content);
        Assert.True(clock.Elapsed < NoWait, $"It waited {clock.Elapsed.TotalMilliseconds} ms.");
    }

    [Fact]
    public async Task A_read_gives_null_after_half_a_second_on_Windows_and_at_once_elsewhere_when_the_temporary_file_of_a_live_process_never_becomes_the_file()
    {
        await TemporaryFileOfAsync(OwnerOfThisProcess());
        Stopwatch clock = Stopwatch.StartNew();

        byte[]? content = await Storage.ReadFileAsync(["ventas"], FILE_NAME, CancellationToken.None);

        Assert.Null(content);
        if(OperatingSystem.IsWindows())
            Assert.InRange(clock.Elapsed, TimeSpan.FromMilliseconds(450), TimeSpan.FromSeconds(3));
        else
            Assert.True(clock.Elapsed < NoWait, $"It waited {clock.Elapsed.TotalMilliseconds} ms.");
    }

    [Fact]
    public async Task A_file_read_while_it_is_saved_over_many_times_gives_always_a_whole_version_of_it()
    {
        const int REPLACEMENTS = 10000;
        const int READERS = 8;
        byte[][] versions = [Bytes("first version"), Bytes("second")];
        await Storage.SaveFileAsync(["ventas"], FILE_NAME, versions[0], flushToDisk: false, CancellationToken.None);
        bool finished = false;

        Task replacing = Task.Run(async () =>
        {
            try
            {
                for(int number = 0; number < REPLACEMENTS; number++)
                    await Storage.SaveFileAsync(["ventas"], FILE_NAME, versions[number % 2], flushToDisk: false, CancellationToken.None);
            }
            finally
            {
                Volatile.Write(ref finished, true);
            }
        });
        Task[] reading = Enumerable.Range(0, READERS).Select(_ => Task.Run(async () =>
        {
            while(!Volatile.Read(ref finished))
            {
                byte[]? content = await Storage.ReadFileAsync(["ventas"], FILE_NAME, CancellationToken.None);
                Assert.NotNull(content);
                Assert.Contains(versions, version => version.AsSpan().SequenceEqual(content));
                using MemoryStream copy = new MemoryStream();
                Assert.True(await Storage.ReadFileAsync(["ventas"], FILE_NAME, copy, CancellationToken.None));
                Assert.NotNull(await Storage.ReadFileRangesAsync(["ventas"], FILE_NAME, [new AmbesaSqlFileRange(0, 1)], CancellationToken.None));
                Assert.NotNull(await Storage.GetFileLengthAsync(["ventas"], FILE_NAME, CancellationToken.None));
            }
        })).ToArray();

        await Task.WhenAll([replacing, .. reading]).WaitAsync(TimeSpan.FromMinutes(2));
    }

    private async Task<string> TemporaryFileOfAsync(string owner)
    {
        string temporaryFile = Path.Combine(DiskFolder, FILE_NAME + ".tmp-" + owner + "-" + Guid.NewGuid().ToString("N"));
        await File.WriteAllTextAsync(temporaryFile, NEW_CONTENT);
        return temporaryFile;
    }

    private async Task<string?> ReadAsync(string read)
    {
        string? content = null;
        if(read == "whole")
        {
            byte[]? bytes = await Storage.ReadFileAsync(["ventas"], FILE_NAME, CancellationToken.None);
            content = bytes is null ? null : Encoding.UTF8.GetString(bytes);
        }
        else if(read == "stream")
        {
            using MemoryStream copy = new MemoryStream();
            content = await Storage.ReadFileAsync(["ventas"], FILE_NAME, copy, CancellationToken.None) ? Encoding.UTF8.GetString(copy.ToArray()) : null;
        }
        else if(read == "ranges")
        {
            AmbesaSqlFileRanges? ranges = await Storage.ReadFileRangesAsync(["ventas"], FILE_NAME, [new AmbesaSqlFileRange(0, NEW_CONTENT.Length)], CancellationToken.None);
            content = ranges is null ? null : Encoding.UTF8.GetString(ranges.Contents[0]);
        }
        else if(read == "open")
        {
            await using Stream? opened = await Storage.OpenFileAsync(["ventas"], FILE_NAME, CancellationToken.None);
            content = opened is null ? null : await new StreamReader(opened).ReadToEndAsync();
        }
        else
        {
            long? length = await Storage.GetFileLengthAsync(["ventas"], FILE_NAME, CancellationToken.None);
            content = length?.ToString(CultureInfo.InvariantCulture);
        }
        return content;
    }

    private static string OwnerOfThisProcess()
    {
        using Process process = Process.GetCurrentProcess();
        return process.Id.ToString(CultureInfo.InvariantCulture) + "-" + process.StartTime.ToUniversalTime().Ticks.ToString(CultureInfo.InvariantCulture);
    }

    private static byte[] Bytes(string text) => Encoding.UTF8.GetBytes(text);
}
