using System.Buffers;

namespace Odinson.Documents;

// Writes values to a stream as they come. Values that are there already are sent together; as soon as the next one is
// not, what is written so far goes out, so that nobody at the other end waits for a value that exists.
internal sealed class ElementOutput(Stream stream, ElementFraming framing)
{
    private const int SendSize = 16 * 1024;

    private readonly PooledOutput _buffer = new();

    public async ValueTask WriteAsync<T>(IAsyncEnumerable<T?> values, CancellationToken cancellationToken)
        where T : IJson<T>
    {
        using PooledOutput buffer = _buffer;
        using var source = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        buffer.Write(framing.Start);
        IAsyncEnumerator<T?> value = values.GetAsyncEnumerator(source.Token);
        await using (value.ConfigureAwait(false))
        {
            bool isFirst = true;
            while (await MoveNextAsync(value, source, cancellationToken).ConfigureAwait(false))
            {
                if (!isFirst)
                    buffer.Write(framing.Separator);
                isFirst = false;
                Write(value.Current);
                buffer.Write(framing.Terminator);
                if (buffer.Length >= SendSize)
                    await SendAsync(cancellationToken).ConfigureAwait(false);
            }
        }

        buffer.Write(framing.End);
        await SendAsync(cancellationToken).ConfigureAwait(false);
    }

    private void Write<T>(T? value)
        where T : IJson<T>
    {
        var writer = new JsonWriter(_buffer, framing.Depth);
        if (value is null)
            writer.WriteNull();
        else
            value.WriteJson(ref writer);
        writer.End();
    }

    private async ValueTask<bool> MoveNextAsync<T>(IAsyncEnumerator<T> values, CancellationTokenSource source, CancellationToken cancellationToken)
    {
        ValueTask<bool> next = values.MoveNextAsync();
        if (next.IsCompleted)
            return await next.ConfigureAwait(false);

        Task<bool> pending = next.AsTask();
        try
        {
            await SendAsync(cancellationToken).ConfigureAwait(false);
            await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            // The values can only be disposed of once they have stopped.
            await source.CancelAsync().ConfigureAwait(false);
            await ((Task)pending).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            throw;
        }

        return await pending.ConfigureAwait(false);
    }

    private async ValueTask SendAsync(CancellationToken cancellationToken)
    {
        if (_buffer.Length == 0)
            return;
        await stream.WriteAsync(_buffer.WrittenMemory, cancellationToken).ConfigureAwait(false);
        _buffer.Reset();
    }
}
