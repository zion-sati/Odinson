using System.Buffers;

namespace Odinson.Documents;

// A growing buffer from the shared pool. A full part of it stays where it is, and a new one comes after it. So nothing is copied
// before the end, and then once.
internal class PooledOutput(int size = PooledOutput.InitialSize) : IBufferWriter<byte>, IDisposable
{
    protected const int InitialSize = 1024;

    // Clearing a larger buffer each time would make every small value after a large one slow, unless they are all large. And parts
    // up to here are copied and cleared while the processor still has them near.
    private const int LargestKept = 64 * 1024;

    // For large documents a new part is at least this share of what there is, or they would have too many.
    private const int PartShare = 8;

    private byte[] _buffer = ArrayPool<byte>.Shared.Rent(size);
    private int _length;

    // The full parts before the buffer, the last one first.
    private Part? _before;
    private int _lengthBefore;

    // Whether a part of the buffer was handed out and nobody has said yet how much of it was written.
    private bool _isHandedOut;

    public int Length => _lengthBefore + _length;

    public ReadOnlySpan<byte> Written => WrittenMemory.Span;

    public ReadOnlyMemory<byte> WrittenMemory
    {
        get
        {
            if (_before is not null)
                Join(0);
            return _buffer.AsMemory(0, _length);
        }
    }

    protected int Free => _buffer.Length - _length;

    // Comes before something is written that perhaps can't be written again.
    public virtual void KeepAll()
    {
    }

    // What was written. Comes last, before Dispose.
    public byte[] TakeBytes()
    {
        byte[] bytes = GC.AllocateUninitializedArray<byte>(Length);
        Take(bytes);
        return bytes;
    }

    // Starts again. The old content is cleared now, as Dispose only knows the new one. All of the buffer, as the start of a value
    // that did not fit may stand after what was written.
    public void Reset()
    {
        ReturnBefore();
        _buffer.AsSpan().Clear();
        _length = 0;
        if (_buffer.Length <= Math.Max(LargestKept, size))
            return;

        // If there is no memory for the new one, the old one stays and goes back once, in Dispose.
        byte[] smaller = ArrayPool<byte>.Shared.Rent(InitialSize);
        SharedBuffer.Return(_buffer, used: 0);
        _buffer = smaller;
    }

    // Changes a byte that was written. Nobody else can do that, as what was written may be in another buffer by now.
    public void Replace(int position, byte value)
    {
        int start = _lengthBefore;
        byte[] buffer = _buffer;
        for (Part? part = _before; position < start; part = part.Before)
        {
            buffer = part!.Buffer;
            start -= part.Length;
        }

        buffer[position - start] = value;
    }

    public void Advance(int count)
    {
        _length += count;
        _isHandedOut = false;
    }

    public Memory<byte> GetMemory(int sizeHint = 0)
    {
        Reserve(Math.Max(sizeHint, 1));
        return _buffer.AsMemory(_length);
    }

    public Span<byte> GetSpan(int sizeHint = 0)
    {
        Reserve(Math.Max(sizeHint, 1));
        return _buffer.AsSpan(_length);
    }

    public void Dispose()
    {
        ReturnBefore();
        byte[] buffer = _buffer;
        int used = _isHandedOut ? buffer.Length : _length;
        _buffer = [];
        _length = 0;
        _isHandedOut = false;
        if (buffer.Length > 0)
            SharedBuffer.Return(buffer, used);
    }

    // Called when the buffer has less room than this.
    protected virtual void MakeRoom(int size)
    {
        // The little before a long string moves, so that there is only one part.
        bool moves = _length == 0 || (_before is null && _length <= size / PartShare);
        long usual = Math.Max(Math.Min(2L * _buffer.Length, LargestKept), Length / PartShare);
        long needed = moves ? (long)size + _length : size;
        byte[] next = ArrayPool<byte>.Shared.Rent(checked((int)Math.Max(needed, Math.Min(usual, Array.MaxLength - Length))));
        if (moves)
        {
            _buffer.AsSpan(0, _length).CopyTo(next);
            SharedBuffer.Return(_buffer, _buffer.Length);
        }
        else
        {
            _lengthBefore = checked(_lengthBefore + _length);
            _before = new Part(_buffer, _length, _before);
            _length = 0;
        }

        _buffer = next;
    }

    // Makes one buffer of all there is, with room for more.
    protected void Join(int room)
    {
        int length = Length;
        byte[] all = ArrayPool<byte>.Shared.Rent(checked(length + room));
        Take(all);
        SharedBuffer.Return(_buffer, _buffer.Length);
        _buffer = all;
        _length = length;
    }

    private void Reserve(int size)
    {
        _isHandedOut = true;
        if (Free < size)
            MakeRoom(size);
    }

    // Moves all that was written to a destination that has room for it. From first to last, which processors expect: backwards it
    // took a Skylake an eighth longer to write 130 KB.
    private void Take(Span<byte> destination)
    {
        Copy(_before, destination);
        _buffer.AsSpan(0, _length).CopyTo(destination[_lengthBefore..]);
        ReturnBefore();
    }

    // The result is where the next part goes.
    private static int Copy(Part? part, Span<byte> destination)
    {
        if (part is null)
            return 0;
        int start = Copy(part.Before, destination);
        part.Buffer.AsSpan(0, part.Length).CopyTo(destination[start..]);
        return start + part.Length;
    }

    private void ReturnBefore()
    {
        while (_before is { } part)
            Return(part);
        _lengthBefore = 0;
    }

    // The whole buffer is cleared, as the start of a value that did not fit may stand after what was written.
    private void Return(Part part)
    {
        _before = part.Before;
        SharedBuffer.Return(part.Buffer, part.Buffer.Length);
    }

    private sealed class Part(byte[] buffer, int length, Part? before)
    {
        public byte[] Buffer => buffer;

        public int Length => length;

        public Part? Before => before;
    }
}
