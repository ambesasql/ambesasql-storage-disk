using System.IO.MemoryMappedFiles;
using AmbesaSql.Entities.Interfaces.Storage;

namespace AmbesaSql.Storage.Disk;

/// <summary>
/// Numbers in a file mapped into the memory of every process that opens it: the system keeps one copy of its pages for all of
/// them, also for the containers that share the volume, so a write of one is seen by the others at once. The file stays open
/// with every sharing mode, so the folder can still be listed and other processes can map it too. Nothing may use it once
/// disposed: the pages are no longer mapped.
/// </summary>
internal sealed unsafe class DiskSharedCounters : IAmbesaSqlSharedCounters
{
    private readonly MemoryMappedFile Mapping;
    private readonly MemoryMappedViewAccessor View;
    private readonly long* First;
    private readonly int Count;
    private int Disposed;

    private DiskSharedCounters(MemoryMappedFile mapping, MemoryMappedViewAccessor view, int count)
    {
        Mapping = mapping;
        View = view;
        Count = count;
        byte* pointer = null;
        View.SafeMemoryMappedViewHandle.AcquirePointer(ref pointer);
        First = (long*)(pointer + View.PointerOffset);
    }

    public static DiskSharedCounters Open(string filePath, int count)
    {
        long length = (long)count * sizeof(long);
        FileStream? openedFile = null;
        TransientFileSystemRetry.Run(() => openedFile = new FileStream(filePath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.ReadWrite | FileShare.Delete));
        FileStream file = openedFile!;
        MemoryMappedFile? mapping = null;
        DiskSharedCounters counters;
        try
        {
            if(file.Length < length)
                file.SetLength(length);
            mapping = MemoryMappedFile.CreateFromFile(file, null, length, MemoryMappedFileAccess.ReadWrite, HandleInheritability.None, leaveOpen: false);
            counters = new DiskSharedCounters(mapping, mapping.CreateViewAccessor(0, length, MemoryMappedFileAccess.ReadWrite), count);
        }
        catch(Exception)
        {
            if(mapping is null)
                file.Dispose();
            else
                mapping.Dispose();
            throw;
        }
        return counters;
    }

    public long Read(int position) => Interlocked.CompareExchange(ref At(position), 0, 0);

    public void Write(int position, long value) => Interlocked.Exchange(ref At(position), value);

    public long CompareExchange(int position, long value, long comparand) => Interlocked.CompareExchange(ref At(position), value, comparand);

    public void Dispose()
    {
        if(Interlocked.Exchange(ref Disposed, 1) == 0)
        {
            View.SafeMemoryMappedViewHandle.ReleasePointer();
            View.Dispose();
            Mapping.Dispose();
        }
    }

    private ref long At(int position)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref Disposed) == 1, this);
        ArgumentOutOfRangeException.ThrowIfNegative(position);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(position, Count);
        return ref First[position];
    }
}
