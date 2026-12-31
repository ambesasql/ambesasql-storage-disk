namespace AmbesaSql.Storage.Disk.Tests;

/// <summary>A stream that gives some bytes and then fails, as the content of a BLOB whose source breaks halfway.</summary>
internal sealed class FailingStream : Stream
{
    private bool GaveFirstBytes;

    public override bool CanRead => true;
    public override bool CanSeek => false;
    public override bool CanWrite => false;
    public override long Length => throw new NotSupportedException();
    public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

    public override int Read(byte[] buffer, int offset, int count)
    {
        if(GaveFirstBytes)
            throw new IOException("The source of the content broke.");
        GaveFirstBytes = true;
        buffer[offset] = (byte)'x';
        return 1;
    }

    public override void Flush()
    {
    }

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
}
