using AmbesaSql.Storage.Disk;

namespace Microsoft.Extensions.DependencyInjection;

public static class DiskStorageRegistration
{
    /// <summary>
    /// Saves the files of the engine on disk, the databases in the folder Databases next to the executable and the license
    /// in Configuration, next to it. The engine also needs a random generator: <c>AddAmbesaSql(options => options.UseDisk())</c>, from AmbesaSql.Disk, brings both.
    /// </summary>
    public static AmbesaSqlOptions UseDiskStorage(this AmbesaSqlOptions options) =>
        options.UseStorage<DiskStorage>().UseDefaultConfigurationStorage(DiskStorage.ForConfiguration());
}
