# AmbesaSQL® storage on disk

Where the engine keeps its files on disk: `options.UseDiskStorage()`. The disk has to be local; it tells the engine which folders are of the network.

| Project | How you get it |
|---|---|
| `AmbesaSql.Storage.Disk` | NuGet: `AmbesaSql.Storage.Disk` |

Its tests are in the same solution: `AmbesaSql.Storage.Disk.Tests`, which also runs the contract tests of `ambesasql-abstractions` (cloned next to this one). They test the project of this repository, not its package: `dotnet test`.

## Building

```
dotnet build
```

It needs the .NET 11 SDK and the engine (`AmbesaSql`), as a NuGet package. The engine is not on nuget.org yet: until it is, this repository can be read but not built.

`AmbesaSql.Storage.Disk.Tests/Container` has two checks on Linux, with Docker: the whole battery, and the network folders against real mounts.

## License

The source is visible, not free: you may read it, not use, change or redistribute it. See [LICENSE.md](LICENSE.md). What is compiled from it is used under the EULA ([EULA.txt](EULA.txt)).

© Sergi Ortiz Gómez. AmbesaSQL® is a registered trademark.