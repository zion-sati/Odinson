using System.Buffers;
using System.ComponentModel;
using System.IO.Pipelines;
using System.Text;

namespace Odinson.Documents;

/// <summary>For generated code: writes whole documents to the places they go to.</summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public static class JsonTarget
{
    /// <summary>Writes a document to an output that grows.</summary>
    public static void Write<T>(T value, IBufferWriter<byte> output)
        where T : IJson<T>
    {
        var writer = new JsonWriter(output);
        value.WriteJson(ref writer);
        writer.End();
    }

    /// <summary>Writes a document into a buffer. False if it is too small.</summary>
    public static bool TryWrite<T>(T value, Span<byte> destination, out int bytesWritten)
        where T : IJson<T>
    {
        var writer = new JsonWriter(destination);
        value.WriteJson(ref writer);
        return writer.TryEnd(out bytesWritten);
    }

    /// <summary>Writes a document to a stream.</summary>
    public static void Write<T>(T value, Stream output)
        where T : IJson<T>
    {
        ArgumentNullException.ThrowIfNull(output);
        using var buffer = new StreamOutput(output);
        WriteAll(value, buffer);
        buffer.SendRest();
    }

    /// <summary>Writes a document to a stream.</summary>
    public static ValueTask WriteAsync<T>(T value, Stream output, CancellationToken cancellationToken)
        where T : IJson<T>
    {
        ArgumentNullException.ThrowIfNull(output);
        return WriteAllAsync(value, output, cancellationToken);
    }

    /// <summary>Writes a document to a pipe and flushes it. The pipe's writer stays open.</summary>
    public static ValueTask WriteAsync<T>(T value, PipeWriter output, CancellationToken cancellationToken)
        where T : IJson<T>
    {
        ArgumentNullException.ThrowIfNull(output);
        return WriteAllAsync(value, output, cancellationToken);
    }

    /// <summary>Writes a document as text.</summary>
    public static string ToText<T>(T value)
        where T : IJson<T>
    {
        using var buffer = new PooledOutput();
        WriteAll(value, buffer);
        return Encoding.UTF8.GetString(buffer.Written);
    }

    /// <summary>Writes a document as bytes.</summary>
    public static byte[] ToBytes<T>(T value)
        where T : IJson<T>
    {
        using var buffer = new PooledOutput();
        WriteAll(value, buffer);
        return buffer.TakeBytes();
    }

    internal static void WriteAll<T>(T value, PooledOutput output)
        where T : IJson<T>
    {
        var writer = new JsonWriter(output);
        value.WriteJson(ref writer);
        writer.End(output);
    }

    // All that needs the type comes before the first wait, as compilers make an asynchronous method again for each type.
    private static ValueTask WriteAllAsync<T>(T value, Stream stream, CancellationToken cancellationToken)
        where T : IJson<T>
    {
        var output = new DocumentOutput();
        Exception? error;
        do
        {
            error = null;
            try
            {
                JsonWriter writer = output.Start();
                value.WriteJson(ref writer);
                writer.End(output);
            }
            catch (Exception exception)
            {
                error = exception;
            }
        }
        while (output.StartsAgain(error));

        return error is null ? output.SendAsync(stream, cancellationToken) : ValueTask.FromException(error);
    }

    private static async ValueTask WriteAllAsync<T>(T value, PipeWriter output, CancellationToken cancellationToken)
        where T : IJson<T>
    {
        Write(value, output);
        FlushResult result = await output.FlushAsync(cancellationToken).ConfigureAwait(false);
        if (result.IsCanceled)
            throw new OperationCanceledException("Writing to the pipe was canceled.");
    }
}
