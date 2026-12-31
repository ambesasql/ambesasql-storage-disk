using AmbesaSql.Entities.Interfaces.Storage;
using Microsoft.Win32.SafeHandles;

namespace AmbesaSql.Storage.Disk;

/// <summary>What <see cref="DiskStorage"/> does on a file besides saving and reading it whole: overwriting, ranges, its length and a stream to read it.</summary>
internal static class DiskFileAccess
{
    private const int READ_BUFFER_LENGTH = 81920;
    private const int UNBUFFERED = 0;

    public static byte[]? ReadAll(string filePath)
    {
        using SafeFileHandle? file = OpenIfItExists(filePath, FileOptions.None);
        return file is null ? null : ReadRange(file, new AmbesaSqlFileRange(0, checked((int)RandomAccess.GetLength(file))));
    }

    public static AmbesaSqlFileRanges? ReadRanges(string filePath, IReadOnlyList<AmbesaSqlFileRange> ranges)
    {
        AmbesaSqlFileRanges? result = null;
        using SafeFileHandle? file = OpenIfItExists(filePath, FileOptions.RandomAccess);
        if(file is not null)
        {
            long fileLength = RandomAccess.GetLength(file);
            if(ranges.All(range => range.Start >= 0 && range.Length >= 0 && range.Start + range.Length <= fileLength))
                result = new AmbesaSqlFileRanges(fileLength, ranges.Select(range => ReadRange(file, range)).ToList());
        }
        return result;
    }

    // Opening it is retried, as moving or deleting, because the antivirus opens a file for a moment right after it is written.
    // The bytes are written at once without the buffer of a FileStream, which would be allocated on every write. Others may read or
    // delete it meanwhile: a read without a lock may have it open, and is repeated when it reads it halfway.
    public static void Overwrite(string filePath, ReadOnlySpan<byte> content, bool flushToDisk)
    {
        FileStream? openedFile = null;
        TransientFileSystemRetry.Run(() => openedFile = MissingFolderCreator.Open(filePath, () => new FileStream(filePath, FileMode.Create, FileAccess.Write, FileShare.Read | FileShare.Delete, UNBUFFERED)));
        using FileStream file = openedFile!;
        file.Write(content);
        file.Flush(flushToDisk);
    }

    public static long? LengthOf(string filePath) => DiskSavesGoingOn.LookAgainWhileSaved(filePath, () => LengthIfItExists(filePath), length => length is not null);

    private static long? LengthIfItExists(string filePath)
    {
        FileInfo file = new FileInfo(filePath);
        return file.Exists ? file.Length : null;
    }

    public static Stream? OpenToRead(string filePath)
    {
        SafeFileHandle? file = OpenIfItExists(filePath, FileOptions.Asynchronous);
        return file is null ? null : new FileStream(file, FileAccess.Read, READ_BUFFER_LENGTH, isAsync: true);
    }

    // Opening it is retried because a save replacing it right then refuses the open for a moment; only a missing file gives null,
    // and not while a save is renaming its temporary file over it.
    // It lets others move a file over it or delete it while it is open: the read goes on with what it opened.
    private static SafeFileHandle? OpenIfItExists(string filePath, FileOptions options) =>
        DiskSavesGoingOn.LookAgainWhileSaved(filePath, () => OpenOnce(filePath, options), file => file is not null);

    private static SafeFileHandle? OpenOnce(string filePath, FileOptions options)
    {
        SafeFileHandle? file = null;
        TransientFileSystemRetry.Run(() =>
        {
            try
            {
                file = File.OpenHandle(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, options);
            }
            catch(Exception missingFile) when(missingFile is FileNotFoundException or DirectoryNotFoundException)
            {
                file = null;
            }
        });
        return file;
    }

    private static byte[] ReadRange(SafeFileHandle file, AmbesaSqlFileRange range)
    {
        byte[] result = new byte[range.Length];
        int bytesRead = 0;
        int lastRead = -1;
        while(bytesRead < range.Length && lastRead != 0)
        {
            lastRead = RandomAccess.Read(file, result.AsSpan(bytesRead), range.Start + bytesRead);
            bytesRead += lastRead;
        }
        if(bytesRead < range.Length)
            throw new EndOfStreamException($"The file ended before {range.Start + range.Length} bytes.");
        return result;
    }
}
