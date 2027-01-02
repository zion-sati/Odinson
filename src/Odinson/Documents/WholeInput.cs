using System.Buffers;

namespace Odinson.Documents;

// The bytes of one document, which arrive in pieces. A buffer of up to a megabyte is from the shared pool. A larger one is
// not, because the pool would keep it. It has the size that the stream announces, or grows by a megabyte at a time, as the
// old and the new half of a buffer that doubles would both be in memory. Each thread uses one input again and again, so that a
// small document allocates nothing for it. That of a document that is read asynchronously can go from thread to thread.
internal sealed class WholeInput
{
    [ThreadStatic]
    private static WholeInput? s_free;

    private const int SmallSize = 4096;
    private const int LargeSize = 1024 * 1024;

    private byte[] _bytes = [];
    private int _length;
    private bool _isShared;

    // Whether the rest of the buffer was handed out and nobody has said yet how much of it was filled.
    private bool _isHandedOut;

    // Whether the next buffer would be a large one.
    private bool _isLarge;

    // Large buffers that are full. The last one is in _bytes.
    private Full? _full;
    private long _fullLength;

    private Stream _stream = Stream.Null;

    // Takes all that comes, once the document turned out to be large.
    private PieceInput? _pieces;

    private WholeInput()
    {
    }

    public static WholeInput For(Stream stream)
    {
        WholeInput input = s_free ?? new WholeInput();
        s_free = null;
        input._stream = stream;
        input.Take(SmallSize);
        return input;
    }

    // Reads to the stream's end. False if the document is large and goes on: then Begin comes, and this once more.
    public bool TryRead()
    {
        while (GetFree() is { IsEmpty: false } free)
        {
            int read = _stream.Read(free.Span);
            Fill(read);
            if (read == 0)
                return true;
        }

        return !_isLarge;
    }

    public async ValueTask<bool> TryReadAsync(CancellationToken cancellationToken)
    {
        while (GetFree() is { IsEmpty: false } free)
        {
            int read = await _stream.ReadAsync(free, cancellationToken).ConfigureAwait(false);
            Fill(read);
            if (read == 0)
                return true;
        }

        return !_isLarge;
    }

    // The value in pieces, or null if it can only be read as a whole.
    public void Begin(JsonPieces? root)
    {
        _isLarge = false;
        if (root is null)
            MakeRoom();
        else
            _pieces = new PieceInput(root, LargeSize, _bytes, Announced(_stream));
    }

    // Room for at least one more byte. None if nothing more is wanted for now.
    private Memory<byte> GetFree()
    {
        if (_pieces is not null)
            return _pieces.GetFree();
        if (_length == _bytes.Length)
        {
            _isLarge = _isShared && NextSize() >= LargeSize;
            if (_isLarge)
                return default;
            MakeRoom();
        }

        _isHandedOut = true;
        return _bytes.AsMemory(_length);
    }

    private void Fill(int count)
    {
        if (_pieces is not null)
        {
            _pieces.Fill(count);
            return;
        }

        _length += count;
        _isHandedOut = false;
    }

    // For the whole document. Of one that was read in pieces, for what is left.
    public JsonReader Finish() => _pieces is null ? new JsonReader(ByteOrderMark.Skip(Join())) : _pieces.Finish();

    // Comes when that was read, and throws the document's first error.
    public void Check(ref JsonReader reader)
    {
        reader.ExpectEnd();
        _pieces?.Check(reader);
        reader.ThrowIfFailed();
    }

    // The document in one piece.
    private ReadOnlySpan<byte> Join()
    {
        if (_full is null)
            return _bytes.AsSpan(0, _length);
        byte[] all = GC.AllocateUninitializedArray<byte>(checked((int)(_fullLength + _length)));
        int position = (int)_fullLength;
        _bytes.AsSpan(0, _length).CopyTo(all.AsSpan(position));
        for (Full? full = _full; full is not null; full = full.Before)
        {
            position -= full.Bytes.Length;
            full.Bytes.AsSpan().CopyTo(all.AsSpan(position));
        }

        _full = null;
        _bytes = all;
        return all;
    }

    // After this it may already read another document.
    public void Return()
    {
        if (_isShared)
            SharedBuffer.Return(_bytes, _isHandedOut ? _bytes.Length : _length);
        _bytes = [];
        _length = 0;
        _isShared = false;
        _isHandedOut = false;
        _isLarge = false;
        _full = null;
        _fullLength = 0;
        _stream = Stream.Null;
        _pieces = null;
        s_free = this;
    }

    // How many bytes are left to read, as far as the stream knows. Only a hint: what counts is where the stream ends.
    private static long Announced(Stream stream)
    {
        try
        {
            if (!stream.CanSeek)
                return 0;
            long length = stream.Length;
            long position = stream.Position;
            return length > position ? length - position : 0;
        }
        catch (Exception)
        {
            // If the stream is unusable, reading from it says so.
            return 0;
        }
    }

    private void MakeRoom()
    {
        byte[] full = _bytes;
        if (_isShared)
        {
            Take(NextSize());
            full.AsSpan().CopyTo(_bytes);
            SharedBuffer.Return(full, full.Length);
            return;
        }

        _full = new Full(full, _full);
        _fullLength += full.Length;
        _length = 0;
        Take(LargeSize);
    }

    // One byte more than announced, so that the read that finds the end needs no new room.
    private int NextSize() => (int)Math.Clamp(_bytes.Length + Announced(_stream) + 1, 2 * _bytes.Length, Array.MaxLength);

    private void Take(int size)
    {
        _isShared = size < LargeSize;
        _bytes = _isShared ? ArrayPool<byte>.Shared.Rent(size) : GC.AllocateUninitializedArray<byte>(size);
    }

    private sealed class Full(byte[] bytes, Full? before)
    {
        public byte[] Bytes => bytes;

        public Full? Before => before;
    }
}
