using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Odinson.Reading;

namespace Odinson.Documents;

// Reads a stream value by value and holds no more of it than the value it is at.
internal sealed class ElementInput(Stream stream) : IDisposable
{
    private const int InitialSize = 16 * 1024;

    private InputBuffer _buffer = new(InitialSize);
    private bool _isAtEnd;
    private long _line;
    private long _column;

    public void Dispose() => _buffer.Return();

    public async ValueTask SkipByteOrderMarkAsync(CancellationToken cancellationToken)
    {
        while (ByteOrderMark.MayStart(_buffer.Unread) && await FillAsync(cancellationToken).ConfigureAwait(false))
        {
        }

        // It is not part of the text, so it does not count as a column.
        _buffer.Use(ByteOrderMark.LengthIn(_buffer.Unread));
    }

    // The next byte that is not white space, or -1 at the end of the stream.
    public async ValueTask<int> PeekAsync(CancellationToken cancellationToken)
    {
        do
        {
            SkipWhiteSpace();
            if (_buffer.Unread.Length > 0)
                return _buffer.Unread[0];
        }
        while (await FillAsync(cancellationToken).ConfigureAwait(false));

        return -1;
    }

    // Uses the byte that was just peeked.
    public void UseByte() => Use(1);

    // How long the value is that begins with the byte just peeked. A value that the stream cuts off ends there.
    public async ValueTask<int> FindEndAsync(CancellationToken cancellationToken)
    {
        var scanner = new ValueScanner();
        int length = 0;
        do
        {
            bool isEnd = scanner.TryFindEnd(_buffer.Unread[length..], out int scanned);
            length += scanned;
            if (isEnd)
                return length;
        }
        while (await FillAsync(cancellationToken).ConfigureAwait(false));

        return length;
    }

    public void ReadNull(int length)
    {
        var reader = new JsonReader(_buffer.Unread[..length]);
        reader.TryReadNull();
        reader.EndInside(new JsonOrigin(_line, _column, null));
        Use(length);
    }

    public T? Read<T>(int length, int depth, long? index)
        where T : IJson<T>
    {
        ReadOnlySpan<byte> json = _buffer.Unread[..length];
        var reader = new JsonReader(json, depth);
        var origin = new JsonOrigin(_line, _column, index);
        T? value;
        try
        {
            value = JsonSource.ReadValue<T>(ref reader);
        }
        catch (JsonException) when (reader.Failed)
        {
            // A converter stopped at an error, which only knows its place inside this value.
            reader.EndInside(origin);
            throw;
        }

        reader.EndInside(origin);
        Use(length);
        return value;
    }

    [DoesNotReturn]
    public void Fail(int peeked, long? index) =>
        JsonErrors.ThrowInside(new JsonOrigin(_line, _column, index), [], peeked < 0 ? JsonError.UnexpectedEnd : JsonError.UnexpectedByte, 0, null);

    [DoesNotReturn]
    public void FailAfterValue() => JsonErrors.ThrowInside(new JsonOrigin(_line, _column, null), [], JsonError.DataAfterValue, 0, null);

    private void SkipWhiteSpace()
    {
        ReadOnlySpan<byte> unread = _buffer.Unread;
        int other = unread.IndexOfAnyExcept(" \t\r\n"u8);
        Use(other < 0 ? unread.Length : other);
    }

    private void Use(int count)
    {
        TextPlace.Pass(_buffer.Unread[..count], ref _line, ref _column);
        _buffer.Use(count);
    }

    private async ValueTask<bool> FillAsync(CancellationToken cancellationToken)
    {
        if (_isAtEnd)
            return false;
        int read = await stream.ReadAsync(_buffer.GetFree(), cancellationToken).ConfigureAwait(false);
        _buffer.Fill(read);
        _isAtEnd = read == 0;
        return read > 0;
    }
}
