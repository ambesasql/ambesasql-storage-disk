#:package AmbesaSql.Storage.Disk@1.0.0
// What DiskStorage takes for a network folder on Linux, for network-folder-check.sh: each argument is "network:<folder>" or "local:<folder>",
// asked to the public detector of a storage on a local root. It writes each answer and ends with 0 when all of them are right, 1 otherwise.
//
//   dotnet run NetworkFolderCheck.cs -- network:/mnt/samba/datos local:/data ...
using AmbesaSql.Storage.Disk;

DiskStorage storage = new DiskStorage("/tmp/network-folder-check");
int wrong = 0;
foreach(string expectation in args)
{
    bool expectsNetwork = expectation.StartsWith("network:", StringComparison.Ordinal);
    string folder = expectation[(expectation.IndexOf(':') + 1)..];
    bool isNetwork = await storage.IsNetworkFolderAsync(folder, CancellationToken.None);
    bool right = isNetwork == expectsNetwork;
    if(!right)
        wrong++;
    Console.WriteLine($"{(right ? "ok   " : "WRONG")} {(isNetwork ? "network" : "local  ")} {folder}");
}
Console.WriteLine(wrong == 0 ? "Every folder is what it should be." : $"{wrong} folders are not what they should be.");
return wrong == 0 ? 0 : 1;
