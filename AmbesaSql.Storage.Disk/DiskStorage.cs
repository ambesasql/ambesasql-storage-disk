using AmbesaSql.Entities.Exceptions;
using AmbesaSql.Entities.Interfaces.Storage;

namespace AmbesaSql.Storage.Disk;

/// <summary>
/// Saves the files of the engine on disk, in the folder Databases next to the executable. Saving writes a temporary
/// file, forces it to disk with flushToDisk and renames it over the target, so a crash leaves the old or the new file. The numbers it
/// shares between processes are in a file of the folder mapped into memory.
/// </summary>
public sealed class DiskStorage : IAmbesaSqlStorage, IAmbesaSqlStorageRootOpener, IAmbesaSqlNetworkFolderDetector, IAmbesaSqlSharedCountersOpener, IAmbesaSqlStorageIdentity
{
    private const string DATABASES_FOLDER_NAME = "Databases";
    private const string CONFIGURATION_FOLDER_NAME = "Configuration";

    private readonly string RootFolder;
    private readonly RecentDiskPaths DiskPaths;
    private readonly Func<string, bool> NetworkFolderDetector;

    public DiskStorage() : this(Path.Combine(AppContext.BaseDirectory, DATABASES_FOLDER_NAME))
    {
    }

    /// <summary>The storage of the files of the engine itself, in the folder Configuration next to the executable.</summary>
    public static DiskStorage ForConfiguration() => new DiskStorage(Path.Combine(AppContext.BaseDirectory, CONFIGURATION_FOLDER_NAME));

    /// <summary>
    /// The storage on another root folder than Databases next to the executable: for AmbesaSQL® Server and the tests. An application
    /// registers new DiskStorage() with UseDiskStorage(); its databases go elsewhere with CREATE DATABASE ... LOCATION.
    /// </summary>
    public DiskStorage(string rootFolder) : this(rootFolder, DiskNetworkFolders.IsNetworkFolder)
    {
    }

    /// <summary>
    /// A storage with its own idea of what is a network folder, for the tests, which have no network to rely on: the engine rejects a folder
    /// the detector calls a network one.
    /// </summary>
    public DiskStorage(string rootFolder, Func<string, bool> networkFolderDetector) : this(LocalFolderOrThrow(rootFolder, networkFolderDetector), rootFolder, networkFolderDetector)
    {
    }

    private DiskStorage(string rootFolder, string ownedFolder, Func<string, bool> networkFolderDetector)
    {
        RootFolder = rootFolder;
        NetworkFolderDetector = networkFolderDetector;
        DiskPaths = new RecentDiskPaths(rootFolder);
        DiskInterruptedMoves.SettleIn(rootFolder);
        DiskTemporaryFiles.SweepDeadInBackground(ownedFolder);
    }

    /// <summary>The storage of a database outside the root: only the folder of the database is swept, since the folder above it may hold anything.</summary>
    public IAmbesaSqlStorage OpenRootOf(string databaseFolder) => new DiskStorage(Path.GetDirectoryName(databaseFolder)!, databaseFolder, NetworkFolderDetector);

    public Task<bool> IsNetworkFolderAsync(string folder, CancellationToken cancellationToken) => Task.FromResult(NetworkFolderDetector(folder));

    /// <summary>The full path of its root, without a separator at the end, and in lower case on Windows, where names do not tell cases apart.</summary>
    public string StorageIdentity
    {
        get
        {
            string fullPath = Path.TrimEndingDirectorySeparator(Path.GetFullPath(RootFolder));
            return OperatingSystem.IsWindows() ? fullPath.ToLowerInvariant() : fullPath;
        }
    }

    public Task SaveFileAsync(IReadOnlyList<string> folderPath, string fileName, ReadOnlyMemory<byte> content, bool flushToDisk, CancellationToken cancellationToken) =>
        AtomicFile.WriteAllBytesAsync(DiskPathOf(folderPath, fileName), content, flushToDisk, cancellationToken);

    public Task SaveFileAsync(IReadOnlyList<string> folderPath, string fileName, Stream content, bool flushToDisk, CancellationToken cancellationToken) =>
        AtomicFile.WriteFromStreamAsync(DiskPathOf(folderPath, fileName), content, flushToDisk, cancellationToken);

    public Task OverwriteFileAsync(IReadOnlyList<string> folderPath, string fileName, ReadOnlyMemory<byte> content, bool flushToDisk, CancellationToken cancellationToken)
    {
        DiskFileAccess.Overwrite(DiskPathOf(folderPath, fileName), content.Span, flushToDisk);
        return Task.CompletedTask;
    }

    public Task<byte[]?> ReadFileAsync(IReadOnlyList<string> folderPath, string fileName, CancellationToken cancellationToken) =>
        Task.FromResult(DiskFileAccess.ReadAll(DiskPathOf(folderPath, fileName)));

    public async Task<bool> ReadFileAsync(IReadOnlyList<string> folderPath, string fileName, Stream destination, CancellationToken cancellationToken)
    {
        await using Stream? file = DiskFileAccess.OpenToRead(DiskPathOf(folderPath, fileName));
        if (file is not null)
            await file.CopyToAsync(destination, cancellationToken);
        return file is not null;
    }

    public Task<AmbesaSqlFileRanges?> ReadFileRangesAsync(IReadOnlyList<string> folderPath, string fileName, IReadOnlyList<AmbesaSqlFileRange> ranges, CancellationToken cancellationToken) =>
        Task.FromResult(DiskFileAccess.ReadRanges(DiskPathOf(folderPath, fileName), ranges));

    public Task<Stream?> OpenFileAsync(IReadOnlyList<string> folderPath, string fileName, CancellationToken cancellationToken) =>
        Task.FromResult(DiskFileAccess.OpenToRead(DiskPathOf(folderPath, fileName)));

    public Task<long?> GetFileLengthAsync(IReadOnlyList<string> folderPath, string fileName, CancellationToken cancellationToken) =>
        Task.FromResult(DiskFileAccess.LengthOf(DiskPathOf(folderPath, fileName)));

    public Task<IAmbesaSqlAppendFile> OpenAppendFileAsync(IReadOnlyList<string> folderPath, string fileName, CancellationToken cancellationToken) =>
        Task.FromResult<IAmbesaSqlAppendFile>(DiskAppendFile.Open(DiskPathOf(folderPath, fileName)));

    public Task MoveFileAsync(IReadOnlyList<string> sourceFolderPath, string sourceFileName, IReadOnlyList<string> destinationFolderPath, string destinationFileName,
        bool flushToDisk, CancellationToken cancellationToken)
    {
        DiskFileMove.Run(RootFolder, DiskPathOf(sourceFolderPath, sourceFileName), DiskPathOf(destinationFolderPath, destinationFileName), flushToDisk);
        return Task.CompletedTask;
    }

    public Task DeleteFileAsync(IReadOnlyList<string> folderPath, string fileName, CancellationToken cancellationToken)
    {
        string filePath = DiskPathOf(folderPath, fileName);
        if (File.Exists(filePath))
            TransientFileSystemRetry.Run(() => File.Delete(filePath));
        return Task.CompletedTask;
    }

    public Task<AmbesaSqlFolderContent> ListFolderAsync(IReadOnlyList<string> folderPath, CancellationToken cancellationToken)
    {
        string diskFolder = DiskFolderOf(folderPath);
        AmbesaSqlFolderContent content = Directory.Exists(diskFolder) ? DiskFolderListing.Of(diskFolder) : new AmbesaSqlFolderContent([], []);
        return Task.FromResult(content);
    }

    public Task DeleteFolderAsync(IReadOnlyList<string> folderPath, CancellationToken cancellationToken)
    {
        string diskFolder = DiskFolderOf(folderPath);
        if (Directory.Exists(diskFolder))
            TransientFileSystemRetry.Run(() => Directory.Delete(diskFolder, recursive: true));
        DiskCreatedFolders.ForgetUnder(diskFolder);
        return Task.CompletedTask;
    }

    public Task FlushFolderAsync(IReadOnlyList<string> folderPath, CancellationToken cancellationToken)
    {
        DiskFolderFlush.Flush([DiskFolderOf(folderPath)]);
        return Task.CompletedTask;
    }

    public Task MoveFolderAsync(IReadOnlyList<string> sourceFolderPath, IReadOnlyList<string> destinationFolderPath, bool flushToDisk, CancellationToken cancellationToken)
    {
        string sourcePath = DiskFolderOf(sourceFolderPath);
        string destinationPath = DiskFolderOf(destinationFolderPath);
        if (Directory.Exists(sourcePath))
        {
            DiskCreatedFolders.Create(Path.GetDirectoryName(destinationPath)!);
            DiskFolderMove.Run(RootFolder, sourcePath, destinationPath);
            DiskCreatedFolders.MoveUnder(sourcePath, destinationPath);
            if(flushToDisk)
                DiskFolderFlush.Flush([Path.GetDirectoryName(destinationPath)!, Path.GetDirectoryName(sourcePath)!]);
        }
        return Task.CompletedTask;
    }

    public Task<IDisposable?> TryAcquireLockAsync(IReadOnlyList<string> folderPath, string lockName, AmbesaSqlLockMode mode, CancellationToken cancellationToken) =>
        Task.FromResult(DiskLock.TryAcquire(DiskPathOf(folderPath, lockName), mode));

    public IAmbesaSqlSharedCounters OpenSharedCounters(IReadOnlyList<string> folderPath, string countersName, int count) =>
        DiskSharedCounters.Open(DiskPathOf(folderPath, countersName), count);

    // The folders of the engine are always local, in the server too; only a root opened for a database may not be, and the engine decides on those.
    private static string LocalFolderOrThrow(string rootFolder, Func<string, bool> networkFolderDetector) =>
        networkFolderDetector(rootFolder) ? throw new EngineFolderOnNetworkException(rootFolder) : rootFolder;

    private string DiskFolderOf(IReadOnlyList<string> folderPath) => DiskPaths.FolderOf(folderPath);

    private string DiskPathOf(IReadOnlyList<string> folderPath, string fileName) => DiskPaths.FileOf(folderPath, fileName);
}
