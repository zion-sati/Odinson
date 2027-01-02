using System.Text;

namespace Odinson.Tests.Streams;

// Remembers what was written and where it was flushed, as a bar in the text. Refuses to be written to synchronously.
internal sealed class RecordingStream(int failAtWrite = int.MaxValue, Action<int>? onWrite = null) : Stream
{
    private readonly MemoryStream _written = new();

    public string Text => Encoding.UTF8.GetString(_written.ToArray());

    public int Writes { get; private set; }

    public int LongestWrite { get; private set; }

    public SemaphoreSlim Flushed { get; } = new(0);

    public override bool CanRead => false;

    public override bool CanSeek => false;

    public override bool CanWrite => true;

    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
    {
        await Task.Yield();
        cancellationToken.ThrowIfCancellationRequested();
        if (++Writes >= failAtWrite)
            throw new IOException("The other end is gone.");
        LongestWrite = Math.Max(LongestWrite, buffer.Length);
        _written.Write(buffer.Span);
        onWrite?.Invoke(Writes);
    }

    public override Task FlushAsync(CancellationToken cancellationToken)
    {
        _written.Write("|"u8);
        Flushed.Release();
        return Task.CompletedTask;
    }

    public override void Flush() => throw new NotSupportedException();

    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
}
