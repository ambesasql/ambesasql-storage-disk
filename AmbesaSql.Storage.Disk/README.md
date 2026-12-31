# AmbesaSql.Storage.Disk

The storage on disk of [AmbesaSQL®](https://ambesasql.com), the SQL database that returns complete objects as nested JSON: where the engine embedded in an application keeps its files.

- A crash leaves the old file or the new one, never half of one.
- Several processes of the same machine can use a database at once.
- Local disks on Windows, Linux and macOS. It recognizes network folders, and the engine rejects them.

## You may not need it alone

`AmbesaSql.Disk` brings the engine with this storage, the cryptography and the random generator already chosen:

```
dotnet add package AmbesaSql.Disk
```

Use this package to choose each piece yourself:

```
dotnet add package AmbesaSql.Storage.Disk
dotnet add package AmbesaSql.Cryptography.DotNet
dotnet add package AmbesaSql.Randomness.DotNet
```

```csharp
builder.Services.AddAmbesaSql(options => options
    .UseDiskStorage()
    .UseDotNetCryptography()
    .UseDotNetRandomGenerator());
```

The databases go in the folder `Databases` next to the executable, and `CREATE DATABASE ... LOCATION` puts one elsewhere.

It needs .NET 11.

## License

Its use is governed by the `EULA.txt` of the package. The source is visible in the [repository](https://github.com/ambesasql/ambesasql-storage-disk), under its own license.

© Sergi Ortiz Gómez. AmbesaSQL® is a registered trademark.
