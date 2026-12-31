using AmbesaSql.Storage.ContractTests;

namespace AmbesaSql.Storage.Disk.Tests;

public sealed class DiskFileStorageContractTests : FileStorageContractTests, IDisposable
{
    private readonly TemporaryDiskFolder RootFolder = new TemporaryDiskFolder();
    private readonly DiskStorage DiskStorage;

    public DiskFileStorageContractTests()
    {
        DiskStorage = new DiskStorage(RootFolder.Path);
    }

    protected override IAmbesaSqlStorage Storage => DiskStorage;

    public void Dispose() => RootFolder.Dispose();
}
