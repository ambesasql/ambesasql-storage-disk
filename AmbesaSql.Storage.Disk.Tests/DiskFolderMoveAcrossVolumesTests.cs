using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace AmbesaSql.Storage.Disk.Tests;

/// <summary>Moving a folder across volumes copies and deletes under a note, and a crash at any point leaves the whole folder in one place.</summary>
public sealed class DiskFolderMoveAcrossVolumesTests : IDisposable
{
    private readonly TemporaryDiskFolder RootFolder = new TemporaryDiskFolder();

    public void Dispose() => RootFolder.Dispose();

    [AnotherVolumeFact]
    public async Task A_folder_moved_to_another_volume_arrives_whole_and_leaves_nothing_behind()
    {
        string otherFolder = Path.Combine(AnotherVolumeFactAttribute.RootOfAnotherVolume()!, "AmbesaSqlDiskStorage_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(otherFolder);
        Directory.CreateDirectory(RootFolder.Path);
        string junction = Path.Combine(RootFolder.Path, "linked");
        try
        {
            CreateJunction(junction, otherFolder);
            DiskStorage storage = new DiskStorage(RootFolder.Path);
            await storage.SaveFileAsync(["ventas", "Data"], "1.json", Bytes("{}"), flushToDisk: false, CancellationToken.None);

            await storage.MoveFolderAsync(["ventas"], ["linked", "ventas"], flushToDisk: false, CancellationToken.None);

            Assert.Equal("{}", await File.ReadAllTextAsync(Path.Combine(otherFolder, "ventas", "Data", "1.json")));
            Assert.False(Directory.Exists(Path.Combine(RootFolder.Path, "ventas")));
            Assert.Equal(["ventas"], Directory.GetDirectories(otherFolder).Select(Path.GetFileName));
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
    public void A_crash_before_the_copy_was_whole_leaves_the_source_and_deletes_the_copy()
    {
        LeftMoveNote note = LeftNote();
        CreateFolderWithAFile(note.Source);
        CreateFolderWithAFile(note.Copy);

        _ = new DiskStorage(RootFolder.Path);

        Assert.True(File.Exists(Path.Combine(note.Source, "1.json")));
        Assert.False(Directory.Exists(note.Copy));
        Assert.False(Directory.Exists(note.Destination));
        Assert.False(Directory.Exists(NotesFolder));
    }

    [Fact]
    public void A_crash_after_the_copy_took_its_place_finishes_deleting_the_source()
    {
        LeftMoveNote note = LeftNote();
        CreateFolderWithAFile(note.Source);
        CreateFolderWithAFile(note.Destination);

        _ = new DiskStorage(RootFolder.Path);

        Assert.False(Directory.Exists(note.Source));
        Assert.True(File.Exists(Path.Combine(note.Destination, "1.json")));
        Assert.False(Directory.Exists(NotesFolder));
    }

    [Fact]
    public void A_note_cut_by_a_crash_is_dropped_because_nothing_was_copied_yet()
    {
        Directory.CreateDirectory(NotesFolder);
        File.WriteAllText(Path.Combine(NotesFolder, "cut.json"), "{\"Id\":");

        _ = new DiskStorage(RootFolder.Path);

        Assert.False(Directory.Exists(NotesFolder));
    }

    [Fact]
    public void The_note_of_a_move_going_on_in_another_process_is_not_touched()
    {
        LeftMoveNote note = LeftNote();
        CreateFolderWithAFile(note.Source);
        CreateFolderWithAFile(note.Copy);
        using FileStream running = new FileStream(Path.Combine(NotesFolder, note.Id + ".lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);

        _ = new DiskStorage(RootFolder.Path);

        Assert.NotNull(running);
        Assert.True(Directory.Exists(note.Source));
        Assert.True(Directory.Exists(note.Copy));
    }

    private string NotesFolder => Path.Combine(RootFolder.Path, ".ambesasql", ".moves");

    private LeftMoveNote LeftNote()
    {
        string id = Guid.NewGuid().ToString("N");
        string destination = Path.Combine(RootFolder.Path, "elsewhere", "ventas");
        LeftMoveNote note = new LeftMoveNote(id, Path.Combine(RootFolder.Path, "ventas"), destination, destination + ".moving-" + id);
        Directory.CreateDirectory(NotesFolder);
        File.WriteAllBytes(Path.Combine(NotesFolder, id + ".json"), JsonSerializer.SerializeToUtf8Bytes(note));
        return note;
    }

    private static void CreateFolderWithAFile(string folder)
    {
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "1.json"), "{}");
    }

    private static void CreateJunction(string link, string target)
    {
        using Process? process = Process.Start(new ProcessStartInfo("cmd.exe", $"/c mklink /J \"{link}\" \"{target}\"") { UseShellExecute = false, RedirectStandardOutput = true });
        process!.WaitForExit();
        Assert.Equal(0, process.ExitCode);
    }

    private static byte[] Bytes(string text) => Encoding.UTF8.GetBytes(text);

    /// <summary>The note a move across volumes leaves on disk while it runs, as a crash leaves it: the copy is the destination with .moving- and the id.</summary>
    private sealed record LeftMoveNote(string Id, string Source, string Destination, string Copy);
}
