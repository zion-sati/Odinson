namespace Odinson.Documents;

// Sends a large document to a stream a part at a time. Each part is sent before the next one is written, so that only one of
// them is in memory however slow the other end is. The outline is all but the collections, which belong into its gaps.
internal sealed class PartOutput(Stream stream, ReadOnlyMemory<byte> outline, OutputOutline.Gap? first, int partSize = PartOutput.UsualPartSize) : IDisposable
{
    // With less, a stream that doesn't take its bytes at once makes sending a large document clearly slower.
    public const int UsualPartSize = 240 * 1024;

    // For the end of a part's last value, which seldom fits exactly.
    private const int Spare = 16 * 1024;

    private readonly PooledOutput _buffer = new(partSize + Math.Min(partSize, Spare));

    // The next collection, or the one that is written now, and how much of the outline was used.
    private OutputOutline.Gap? _gap = first;
    private bool _isInGap;
    private int _position;
    private bool _isAtEnd;

    public async ValueTask SendAsync(CancellationToken cancellationToken)
    {
        while (!_isAtEnd)
            await stream.WriteAsync(TakePart(), cancellationToken).ConfigureAwait(false);
    }

    public void Dispose()
    {
        _buffer.Dispose();
        if (_isInGap)
            _gap!.Collection.Dispose();
    }

    private ReadOnlyMemory<byte> TakePart()
    {
        _buffer.Reset();
        while (_buffer.Length < partSize && !_isAtEnd)
        {
            if (_isInGap)
            {
                if (!_gap!.Collection.Write(_buffer, _gap.Depth))
                    Leave(_gap);
                continue;
            }

            ReadOnlyMemory<byte> text = outline[_position..(_gap?.Position ?? outline.Length)];
            bool isLong = _buffer.Length + text.Length > partSize;
            if (isLong && _buffer.Length > 0)
                break;
            _position += text.Length;
            _isInGap = _gap is not null;
            _isAtEnd = !_isInGap;

            // A long text is sent as it is.
            if (isLong)
                return text;
            text.Span.CopyTo(_buffer.GetSpan(text.Length));
            _buffer.Advance(text.Length);
        }

        return _buffer.WrittenMemory;
    }

    private void Leave(OutputOutline.Gap gap)
    {
        _isInGap = false;
        _gap = gap.Next;
        gap.Collection.Dispose();
    }
}
