using System.Diagnostics;
using System.Globalization;

namespace AmbesaSql.Storage.Disk;

/// <summary>
/// The temporary files of the saves of the disk, &lt;file&gt;.tmp-&lt;process&gt;-&lt;start&gt;-&lt;unique&gt;: each one names the
/// process that writes it, so the files of a save that a crash cut can be told from the saves going on. When a storage
/// starts, it sweeps its root in the background and deletes the ones of processes that no longer exist.
/// </summary>
internal static class DiskTemporaryFiles
{
    public const string MARKER = ".tmp-";
    private static readonly string OwnerOfThisProcess = OwnerOf(Process.GetCurrentProcess());

    public static string NewPathFor(string filePath) => filePath + MARKER + OwnerOfThisProcess + "-" + Guid.NewGuid().ToString("N");

    public static bool IsTemporary(string fileName) => fileName.Contains(MARKER, StringComparison.Ordinal);

    /// <summary>Whether a save of a live process has its temporary file for that file in the folder of the file.</summary>
    public static bool IsBeingSaved(string filePath)
    {
        bool beingSaved;
        try
        {
            beingSaved = Directory.EnumerateFiles(Path.GetDirectoryName(filePath)!, Path.GetFileName(filePath) + MARKER + "*").Any(temporaryFile => !IsOfADeadProcess(temporaryFile));
        }
        catch(Exception missingFolder) when(missingFolder is IOException or UnauthorizedAccessException)
        {
            beingSaved = false;
        }
        return beingSaved;
    }

    public static void SweepDeadInBackground(string rootFolder)
    {
        using(ExecutionContext.SuppressFlow())
        {
            _ = Task.Run(() => SweepDead(rootFolder));
        }
    }

    private static void SweepDead(string rootFolder)
    {
        try
        {
            if(Directory.Exists(rootFolder))
            {
                foreach(string temporaryFile in Directory.EnumerateFiles(rootFolder, "*" + MARKER + "*", SearchOption.AllDirectories).Where(IsOfADeadProcess))
                    File.Delete(temporaryFile);
            }
        }
        catch(Exception sweepError) when(sweepError is IOException or UnauthorizedAccessException)
        {
            // A folder deleted or held meanwhile: the next start sweeps again.
        }
    }

    private static bool IsOfADeadProcess(string temporaryFile)
    {
        string fileName = Path.GetFileName(temporaryFile);
        string[] owner = fileName[(fileName.LastIndexOf(MARKER, StringComparison.Ordinal) + MARKER.Length)..].Split('-');
        bool dead = true;
        if(owner.Length == 3 && int.TryParse(owner[0], NumberStyles.None, CultureInfo.InvariantCulture, out int processId))
            dead = !IsAlive(processId, owner[1]);
        return dead;
    }

    private static bool IsAlive(int processId, string start)
    {
        bool alive = OwnerOfThisProcess == processId.ToString(CultureInfo.InvariantCulture) + "-" + start;
        if(!alive)
            alive = IsAnotherAlive(processId, start);
        return alive;
    }

    private static bool IsAnotherAlive(int processId, string start)
    {
        bool alive;
        try
        {
            using Process process = Process.GetProcessById(processId);
            alive = OwnerOf(process) == processId.ToString(CultureInfo.InvariantCulture) + "-" + start;
        }
        catch(ArgumentException)
        {
            alive = false;
        }
        catch(Exception unknown) when(unknown is InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException)
        {
            alive = true;
        }
        return alive;
    }

    private static string OwnerOf(Process process) =>
        process.Id.ToString(CultureInfo.InvariantCulture) + "-" + process.StartTime.ToUniversalTime().Ticks.ToString(CultureInfo.InvariantCulture);
}
