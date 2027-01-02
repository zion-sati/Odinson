namespace Odinson.Documents;

// Writes a document to a stream. One of up to a megabyte is written first and then sent. A larger one is written once more
// without its collections, which are then written and sent in parts.
internal sealed class DocumentOutput : PooledOutput
{
    public const int Limit = 1024 * 1024;

    // Whether something was written that perhaps can't be written again. Then the document has no limit.
    private bool _keepsAll;

    private bool _isStopped;
    private OutputOutline? _outline;

    public JsonWriter Start() => _outline is null ? new JsonWriter(this) : new JsonWriter(this, _outline);

    public override void KeepAll() => _keepsAll = true;

    // Comes after writing with the error that ended it, if one did. True if it has to start again.
    public bool StartsAgain(Exception? error)
    {
        // A converter may have kept the exception for itself.
        if (!_isStopped)
        {
            if (error is not null)
                Dispose();
            return false;
        }

        _isStopped = false;
        _outline = new OutputOutline(this);
        Reset();
        return true;
    }

    public async ValueTask SendAsync(Stream stream, CancellationToken cancellationToken)
    {
        try
        {
            if (_outline is null)
            {
                await stream.WriteAsync(WrittenMemory, cancellationToken).ConfigureAwait(false);
                return;
            }

            using var parts = new PartOutput(stream, WrittenMemory, _outline.First);
            await parts.SendAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            Dispose();
        }
    }

    protected override void MakeRoom(int size)
    {
        if (_outline is null && !_keepsAll && Length + (long)size > Limit)
        {
            _isStopped = true;
            throw new LimitException();
        }

        base.MakeRoom(size);
    }

    private sealed class LimitException : Exception;
}
