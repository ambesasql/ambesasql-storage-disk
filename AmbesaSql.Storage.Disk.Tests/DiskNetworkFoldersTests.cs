using Microsoft.Extensions.DependencyInjection;

namespace AmbesaSql.Storage.Disk.Tests;

/// <summary>
/// What the disk takes for a network folder, asked to its public detector: on this system, and in the form of the paths of Windows. The mount
/// table of Linux and its links are checked in Linux, with a real share (Container/network-folder-check.sh).
/// </summary>
public sealed class DiskNetworkFoldersTests : IDisposable
{
    private const int LONG_FOLDER_LENGTH = 270;
    private readonly TemporaryDiskFolder LocalFolder = new TemporaryDiskFolder();

    public DiskNetworkFoldersTests()
    {
        Directory.CreateDirectory(LocalFolder.Path);
    }

    public void Dispose() => LocalFolder.Dispose();

    [Fact]
    public async Task A_local_folder_is_not_a_network_folder()
    {
        Assert.False(await IsNetworkFolderAsync(LocalFolder.Path));
    }

    [Fact]
    public async Task A_folder_that_does_not_exist_goes_where_its_nearest_parent_is()
    {
        Assert.False(await IsNetworkFolderAsync(Path.Combine(LocalFolder.Path, "does", "not", "exist")));
    }

    [Fact]
    public async Task The_storage_answers_with_the_detection_of_the_system_and_gives_it_to_the_roots_it_opens()
    {
        DiskStorage storage = new DiskStorage(Path.Combine(LocalFolder.Path, "Databases"), folder => folder.EndsWith("ventas", StringComparison.Ordinal));
        DiskStorage opened = (DiskStorage)storage.OpenRootOf(Path.Combine(LocalFolder.Path, "ventas"));

        Assert.True(await opened.IsNetworkFolderAsync(Path.Combine(LocalFolder.Path, "ventas"), CancellationToken.None));
        Assert.False(await opened.IsNetworkFolderAsync(Path.Combine(LocalFolder.Path, "fotos"), CancellationToken.None));
    }

    [Fact]
    public void UseDiskStorage_offers_the_detector_with_the_same_instance()
    {
        ServiceCollection services = new ServiceCollection();
        services.AddAmbesaSql(options => options.UseDiskStorage().UseDotNetCryptography().UseDotNetRandomGenerator());
        using ServiceProvider provider = services.BuildServiceProvider();

        Assert.Same(provider.GetRequiredService<DiskStorage>(), provider.GetRequiredService<IAmbesaSqlNetworkFolderDetector>());
    }

    [Theory]
    [InlineData(@"\\server\share\data", true)]
    [InlineData(@"\\localhost\c$\data", true)]
    [InlineData(@"\\?\UNC\server\share\data", true)]
    [InlineData(@"\\?\unc\server\share\data", true)]
    [InlineData(@"\\?\C:\data", false)]
    [InlineData(@"\\.\C:\data", false)]
    [InlineData(@"C:\data", false)]
    public async Task The_form_of_a_path_of_windows_tells_a_unc_path(string path, bool isUnc)
    {
        if(OperatingSystem.IsWindows())
            Assert.Equal(isUnc, await IsNetworkFolderAsync(path));
    }

    [Fact]
    public async Task An_administrative_share_of_this_machine_is_a_network_folder_also_when_the_folder_does_not_exist()
    {
        if(OperatingSystem.IsWindows())
            Assert.True(await IsNetworkFolderAsync(@"\\localhost\c$\does\not\exist"));
    }

    [SymbolicLinkFact]
    public async Task A_symbolic_link_to_a_network_share_is_a_network_folder()
    {
        if(OperatingSystem.IsWindows())
        {
            Directory.CreateSymbolicLink(Path.Combine(LocalFolder.Path, "link"), @"\\localhost\c$\Windows");

            Assert.True(await IsNetworkFolderAsync(Path.Combine(LocalFolder.Path, "link")));
            Assert.True(await IsNetworkFolderAsync(Path.Combine(LocalFolder.Path, "link", "does", "not", "exist")));
        }
    }

    [SymbolicLinkFact]
    public async Task A_symbolic_link_to_a_network_share_in_a_folder_whose_full_path_passes_the_limit_of_windows_is_a_network_folder()
    {
        if(OperatingSystem.IsWindows())
        {
            string longFolder = LocalFolder.Path;
            while(longFolder.Length < LONG_FOLDER_LENGTH)
                longFolder = Path.Combine(longFolder, new string('a', 40));
            Directory.CreateDirectory(longFolder);
            Directory.CreateSymbolicLink(Path.Combine(longFolder, "link"), @"\\localhost\c$\Windows");

            Assert.True(await IsNetworkFolderAsync(Path.Combine(longFolder, "link")));
            Assert.True(await IsNetworkFolderAsync(Path.Combine(longFolder, "link", "does", "not", "exist")));
        }
    }

    [SymbolicLinkFact]
    public async Task A_symbolic_link_to_a_local_folder_stays_local()
    {
        string target = Path.Combine(LocalFolder.Path, "target");
        Directory.CreateDirectory(target);
        Directory.CreateSymbolicLink(Path.Combine(LocalFolder.Path, "link"), target);

        Assert.False(await IsNetworkFolderAsync(Path.Combine(LocalFolder.Path, "link")));
    }

    [RealNetworkFolderFact]
    public async Task A_real_share_is_a_network_folder_with_and_without_the_folder()
    {
        string folder = RealNetworkFolderFactAttribute.Folder!;

        Assert.True(await IsNetworkFolderAsync(folder));
        Assert.True(await IsNetworkFolderAsync(Path.Combine(folder, "does", "not", "exist")));
    }

    private Task<bool> IsNetworkFolderAsync(string folder) =>
        new DiskStorage(Path.Combine(LocalFolder.Path, "Databases")).IsNetworkFolderAsync(folder, CancellationToken.None);
}
