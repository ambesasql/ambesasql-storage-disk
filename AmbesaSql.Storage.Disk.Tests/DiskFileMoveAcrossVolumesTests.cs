using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace AmbesaSql.Storage.Disk.Tests;

/// <summary>
/// Moving a file across volumes copies and deletes under a note, and a crash at any point leaves the file in the source, with
/// the destination as it was, or in the destination.
/// </summary>
public sealed class DiskFileMoveAcrossVolumesTests : IDisposable
{
    private readonly TemporaryDiskFolder RootFolder = new TemporaryDiskFolder();

    public void Dispose() => RootFolder.Dispose();

    [AnotherVolumeFact]
    public async Task A_file_moved_to_another_volume_replaces_the_destination_and_leaves_nothing_behind()
    {
        string otherFolder = Path.Combine(AnotherVolumeFactAttribute.RootOfAnotherVolume()!, "AmbesaSqlDiskStorage_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(otherFolder);
        Directory.CreateDirectory(RootFolder.Path);
        string junction = Path.Combine(RootFolder.Path, "linked");
        try
        {
            CreateJunction(junction, otherFolder);
            DiskStorage storage = new DiskStorage(RootFolder.Path);
            await storage.SaveFileAsync(["linked", "Data"], "1.json", Bytes("antes, más largo"), flushToDisk: false, CancellationToken.None);
            await storage.SaveFileAsync(["ventas", ".staging"], "1.json", Bytes("después"), flushToDisk: false, CancellationToken.None);

            await storage.MoveFileAsync(["ventas", ".staging"], "1.json", ["linked", "Data"], "1.json", flushToDisk: true, CancellationToken.None);

            Assert.Equal("después", await File.ReadAllTextAsync(Path.Combine(otherFolder, "Data", "1.json")));
            Assert.Equal(["1.json"], Directory.GetFiles(Path.Combine(otherFolder, "Data")).Select(Path.GetFileName));
            Assert.Empty(Directory.GetFiles(Path.Combine(RootFolder.Path, "ventas", ".staging")));
            Assert.False(Directory.Exists(NotesFolder));
        }
        finally
        {
            if(Directory.Exists(junction))
                Directory.Delete(junction);
            Directory.Delete(otherFolder, recursive: true);
        }
    }

    [Fact]
    public void A_crash_before_the_copy_was_whole_leaves_the_source_and_the_destination_as_they_were()
    {
        LeftMoveNote note = LeftNote();
        WriteFile(note.Source, "después");
        WriteFile(note.Destination, "antes");

        _ = new DiskStorage(RootFolder.Path);

        Assert.Equal("después", File.ReadAllText(note.Source));
        Assert.Equal("antes", File.ReadAllText(note.Destination));
        Assert.False(Directory.Exists(NotesFolder));
    }

    [Fact]
    public void A_crash_with_the_copy_whole_finishes_the_move()
    {
        LeftMoveNote note = LeftNote();
        WriteFile(note.Source, "después");
        WriteFile(note.Copy, "después");
        WriteFile(note.Destination, "antes");

        _ = new DiskStorage(RootFolder.Path);

        Assert.False(File.Exists(note.Source));
        Assert.False(File.Exists(note.Copy));
        Assert.Equal("después", File.ReadAllText(note.Destination));
        Assert.False(Directory.Exists(NotesFolder));
    }

    [Fact]
    public void A_crash_after_deleting_the_source_puts_the_copy_in_place_of_the_destination()
    {
        LeftMoveNote note = LeftNote();
        WriteFile(note.Copy, "después");
        WriteFile(note.Destination, "antes");

        _ = new DiskStorage(RootFolder.Path);

        Assert.False(File.Exists(note.Copy));
        Assert.Equal("después", File.ReadAllText(note.Destination));
        Assert.False(Directory.Exists(NotesFolder));
    }

    [Fact]
    public void The_note_of_a_file_move_going_on_in_another_process_is_not_touched()
    {
        LeftMoveNote note = LeftNote();
        WriteFile(note.Source, "después");
        WriteFile(note.Copy, "después");
        using FileStream running = new FileStream(Path.Combine(NotesFolder, note.Id + ".lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);

        _ = new DiskStorage(RootFolder.Path);

        Assert.NotNull(running);
        Assert.True(File.Exists(note.Source));
        Assert.True(File.Exists(note.Copy));
    }

    private string NotesFolder => Path.Combine(RootFolder.Path, ".ambesasql", ".moves");

    private LeftMoveNote LeftNote()
    {
        string id = Guid.NewGuid().ToString("N");
        string destination = Path.Combine(RootFolder.Path, "elsewhere", "Data", "1.json");
        LeftMoveNote note = new LeftMoveNote(id, Path.Combine(RootFolder.Path, "ventas", ".staging", "1.json"), destination, destination + ".moving-" + id, IsFile: true);
        Directory.CreateDirectory(NotesFolder);
        File.WriteAllBytes(Path.Combine(NotesFolder, id + ".json"), JsonSerializer.SerializeToUtf8Bytes(note));
        return note;
    }

    private static void WriteFile(string filePath, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);
        File.WriteAllText(filePath, text);
    }

    private static void CreateJunction(string link, string target)
    {
        using Process? process = Process.Start(new ProcessStartInfo("cmd.exe", $"/c mklink /J \"{link}\" \"{target}\"") { UseShellExecute = false, RedirectStandardOutput = true });
        process!.WaitForExit();
        Assert.Equal(0, process.ExitCode);
    }

    private static byte[] Bytes(string text) => Encoding.UTF8.GetBytes(text);

    /// <summary>The note a file move across volumes leaves on disk while it runs, as a crash leaves it: the copy is the destination with .moving- and the id.</summary>
    private sealed record LeftMoveNote(string Id, string Source, string Destination, string Copy, bool IsFile);
}
