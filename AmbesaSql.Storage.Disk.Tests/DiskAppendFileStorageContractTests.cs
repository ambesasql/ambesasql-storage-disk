using AmbesaSql.Storage.ContractTests;

namespace AmbesaSql.Storage.Disk.Tests;

public sealed class DiskAppendFileStorageContractTests : AppendFileStorageContractTests, IDisposable
{
    private readonly TemporaryDiskFolder RootFolder = new TemporaryDiskFolder();
    private readonly DiskStorage DiskStorage;

    public DiskAppendFileStorageContractTests()
    {
        DiskStorage = new DiskStorage(RootFolder.Path);
    }

    protected override IAmbesaSqlStorage Storage => DiskStorage;

    public void Dispose() => RootFolder.Dispose();
}
