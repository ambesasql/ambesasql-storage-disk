using AmbesaSql.Storage.ContractTests;

namespace AmbesaSql.Storage.Disk.Tests;

public sealed class DiskFilePartsStorageContractTests : FilePartsStorageContractTests, IDisposable
{
    private readonly TemporaryDiskFolder RootFolder = new TemporaryDiskFolder();
    private readonly DiskStorage DiskStorage;

    public DiskFilePartsStorageContractTests()
    {
        DiskStorage = new DiskStorage(RootFolder.Path);
    }

    protected override IAmbesaSqlStorage Storage => DiskStorage;

    public void Dispose() => RootFolder.Dispose();
}
