using AmbesaSql.Entities.Interfaces.Storage;

namespace AmbesaSql.Storage.Disk;

/// <summary>
/// A file of the disk open to append: a FileStream without a buffer, so each line reaches the file as soon as it is written,
/// shared only to read. It is not opened in Append mode, which cannot cut what the file held when it was opened.
/// </summary>
internal sealed class DiskAppendFile : IAmbesaSqlAppendFile
{
    private const int UNBUFFERED = 0;

    private readonly FileStream File;

    private DiskAppendFile(FileStream file)
    {
        File = file;
        Length = file.Length;
        File.Seek(0, SeekOrigin.End);
    }

    public long Length { get; private set; }

    public static DiskAppendFile Open(string filePath)
    {
        FileStream? openedFile = null;
        TransientFileSystemRetry.Run(() => openedFile = MissingFolderCreator.Open(filePath,
            () => new FileStream(filePath, FileMode.OpenOrCreate, FileAccess.Write, FileShare.Read, UNBUFFERED)));
        return new DiskAppendFile(openedFile!);
    }

    public Task AppendAsync(ReadOnlyMemory<byte> content, bool flushToDisk, CancellationToken cancellationToken)
    {
        File.Write(content.Span);
        File.Flush(flushToDisk);
        Length += content.Length;
        return Task.CompletedTask;
    }

    public Task CutAsync(long length, bool flushToDisk, CancellationToken cancellationToken)
    {
        if(length < Length)
        {
            File.SetLength(length);
            File.Seek(0, SeekOrigin.End);
            File.Flush(flushToDisk);
            Length = length;
        }
        return Task.CompletedTask;
    }

    public ValueTask DisposeAsync() => File.DisposeAsync();
}
