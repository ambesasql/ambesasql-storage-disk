using System.Diagnostics;

namespace AmbesaSql.Storage.Disk;

/// <summary>
/// On Windows a rename over a file is not atomic for whoever opens its name: now and then the file is missing for a few
/// milliseconds, with only the temporary file of the save in its folder. A look that does not find the file looks again
/// while a save of a live process has its temporary file there, for half a second at most; without one it answers at once.
/// Only on Windows: elsewhere a rename is atomic, and looking for the temporary file would read every name of the folder,
/// which NTFS finds by its prefix.
/// </summary>
internal static class DiskSavesGoingOn
{
    private static readonly TimeSpan MaximumWait = TimeSpan.FromMilliseconds(500);
    private static readonly TimeSpan DelayBetweenLooks = TimeSpan.FromMilliseconds(1);

    public static TResult LookAgainWhileSaved<TResult>(string filePath, Func<TResult> look, Func<TResult, bool> found)
    {
        TResult result = look();
        if(OperatingSystem.IsWindows() && !found(result) && DiskTemporaryFiles.IsBeingSaved(filePath))
        {
            Stopwatch waited = Stopwatch.StartNew();
            bool saving = true;
            while(saving && !found(result))
            {
                Thread.Sleep(DelayBetweenLooks);
                saving = waited.Elapsed < MaximumWait && DiskTemporaryFiles.IsBeingSaved(filePath);
                result = look();
            }
        }
        return result;
    }
}
