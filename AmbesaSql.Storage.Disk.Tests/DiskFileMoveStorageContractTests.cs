using AmbesaSql.Storage.ContractTests;

namespace AmbesaSql.Storage.Disk.Tests;

public sealed class DiskFileMoveStorageContractTests : FileMoveStorageContractTests, IDisposable
{
    private readonly TemporaryDiskFolder RootFolder = new TemporaryDiskFolder();
    private readonly DiskStorage DiskStorage;

    public DiskFileMoveStorageContractTests()
    {
        DiskStorage = new DiskStorage(RootFolder.Path);
    }

    protected override IAmbesaSqlStorage Storage => DiskStorage;

    public void Dispose() => RootFolder.Dispose();
}
