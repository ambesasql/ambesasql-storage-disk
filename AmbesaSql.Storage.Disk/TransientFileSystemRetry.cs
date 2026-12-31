namespace AmbesaSql.Storage.Disk;

// On Windows an antivirus or the search indexer briefly opens files right after they are
// created, so moving or deleting them (or a folder holding them) can fail for a moment with a
// sharing violation. Those operations are retried a few times; a lasting error still propagates.
internal static class TransientFileSystemRetry
{
    private const int MAXIMUM_ATTEMPTS = 20;
    private static readonly TimeSpan DelayBetweenAttempts = TimeSpan.FromMilliseconds(25);

    public static void Run(Action fileSystemOperation)
    {
        int attempt = 1;
        bool succeeded = false;
        while(!succeeded)
        {
            try
            {
                fileSystemOperation();
                succeeded = true;
            }
            catch(Exception transientError) when(attempt < MAXIMUM_ATTEMPTS && transientError is IOException or UnauthorizedAccessException)
            {
                attempt++;
                Thread.Sleep(DelayBetweenAttempts);
            }
        }
    }
}
