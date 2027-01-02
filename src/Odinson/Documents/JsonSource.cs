using System.Buffers;
using System.ComponentModel;
using System.IO.Pipelines;
using System.Text;
using System.Text.Json;
using System.Text.Unicode;

namespace Odinson.Documents;

/// <summary>For generated code: reads whole documents from the places they come from.</summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public static class JsonSource
{
    private const int LongestCharacter = 3;

    /// <summary>Reads a document. Null gives the default of a class and is an error for a struct.</summary>
    public static T? Read<T>(ReadOnlySpan<byte> utf8Json)
        where T : IJson<T>
    {
        var reader = new JsonReader(utf8Json);
        // As in ReadValue, but a call less: compilers then make one function of a small type's whole read.
        T? value = default(T) is null && reader.TryReadNull() ? default : T.ReadJson(ref reader);
        reader.End();
        return value;
    }

    // The same, but an error is a result and not an exception. Without one the position is 0.
    internal static bool TryRead<T>(ReadOnlySpan<byte> utf8Json, out T? value, out JsonError error, out int bytePosition)
        where T : IJson<T>
    {
        var reader = new JsonReader(utf8Json);
        try
        {
            value = ReadValue<T>(ref reader);
            reader.ExpectEnd();
        }
        catch (JsonException)
        {
            // The methods that converters call throw, and so do converters.
            reader.FailThrown();
            value = default;
        }

        error = reader.Error;
        bytePosition = reader.ErrorPosition;
        if (error == JsonError.None)
            return true;

        // After an error the value holds what was never there.
        value = default;
        return false;
    }

    /// <summary>Reads a document. Several segments are copied together first.</summary>
    public static T? Read<T>(in ReadOnlySequence<byte> utf8Json)
        where T : IJson<T>
    {
        if (utf8Json.IsSingleSegment)
            return Read<T>(utf8Json.FirstSpan);

        int length = checked((int)utf8Json.Length);
        byte[] buffer = ArrayPool<byte>.Shared.Rent(length);
        try
        {
            utf8Json.CopyTo(buffer);
            return Read<T>(buffer.AsSpan(0, length));
        }
        finally
        {
            SharedBuffer.Return(buffer, length);
        }
    }

    /// <summary>Reads a document from text.</summary>
    public static T? Read<T>(string json)
        where T : IJson<T>
    {
        ArgumentNullException.ThrowIfNull(json);
        byte[] buffer = ArrayPool<byte>.Shared.Rent(checked(json.Length * LongestCharacter));
        int length = 0;
        try
        {
            if (Utf8.FromUtf16(json, buffer, out _, out length, replaceInvalidSequences: false) != OperationStatus.Done)
                throw new JsonException("The text contains half of a surrogate pair.");
            return Read<T>(buffer.AsSpan(0, length));
        }
        finally
        {
            SharedBuffer.Return(buffer, length);
        }
    }

    // The same as for bytes. The position is the index of a character.
    internal static bool TryRead<T>(string json, out T? value, out JsonError error, out int position)
        where T : IJson<T>
    {
        ArgumentNullException.ThrowIfNull(json);
        byte[] buffer = ArrayPool<byte>.Shared.Rent(checked(json.Length * LongestCharacter));
        int length = 0;
        try
        {
            if (Utf8.FromUtf16(json, buffer, out position, out length, replaceInvalidSequences: false) != OperationStatus.Done)
            {
                value = default;
                error = JsonError.InvalidText;
                return false;
            }

            ReadOnlySpan<byte> utf8Json = buffer.AsSpan(0, length);
            bool isRead = TryRead(utf8Json, out value, out error, out int bytePosition);
            position = isRead ? 0 : Encoding.UTF8.GetCharCount(utf8Json[..bytePosition]);
            return isRead;
        }
        finally
        {
            SharedBuffer.Return(buffer, length);
        }
    }

    /// <summary>Reads a document from a stream to its end.</summary>
    public static T? Read<T>(Stream utf8Json)
        where T : IJson<T>
    {
        ArgumentNullException.ThrowIfNull(utf8Json);
        WholeInput input = WholeInput.For(utf8Json);
        try
        {
            if (!input.TryRead())
            {
                input.Begin(T.StartPieces());
                input.TryRead();
            }

            return Finish<T>(input);
        }
        finally
        {
            input.Return();
        }
    }

    /// <summary>Reads a document from a stream to its end.</summary>
    public static ValueTask<T?> ReadAsync<T>(Stream utf8Json, CancellationToken cancellationToken)
        where T : IJson<T>
    {
        ArgumentNullException.ThrowIfNull(utf8Json);
        return ReadToEndAsync<T>(utf8Json, cancellationToken);
    }

    /// <summary>Reads a document from a pipe to its end. The pipe's reader stays open.</summary>
    public static ValueTask<T?> ReadAsync<T>(PipeReader utf8Json, CancellationToken cancellationToken)
        where T : IJson<T>
    {
        ArgumentNullException.ThrowIfNull(utf8Json);
        return ReadToEndAsync<T>(utf8Json, cancellationToken);
    }

    // A value, or null where a class allows it.
    internal static T? ReadValue<T>(ref JsonReader reader)
        where T : IJson<T> => default(T) is null && reader.TryReadNull() ? default : T.ReadJson(ref reader);

    private static async ValueTask<T?> ReadToEndAsync<T>(Stream stream, CancellationToken cancellationToken)
        where T : IJson<T>
    {
        WholeInput input = WholeInput.For(stream);
        try
        {
            if (!await input.TryReadAsync(cancellationToken).ConfigureAwait(false))
            {
                input.Begin(T.StartPieces());
                await input.TryReadAsync(cancellationToken).ConfigureAwait(false);
            }

            return Finish<T>(input);
        }
        finally
        {
            input.Return();
        }
    }

    private static T? Finish<T>(WholeInput input)
        where T : IJson<T>
    {
        JsonReader reader = input.Finish();
        T? value = ReadValue<T>(ref reader);
        input.Check(ref reader);
        return value;
    }

    private static async ValueTask<T?> ReadToEndAsync<T>(PipeReader pipe, CancellationToken cancellationToken)
        where T : IJson<T>
    {
        while (true)
        {
            ReadResult result = await pipe.ReadAsync(cancellationToken).ConfigureAwait(false);
            ReadOnlySequence<byte> json = result.Buffer;
            if (result.IsCanceled)
            {
                // The pipe keeps everything and can be read again.
                pipe.AdvanceTo(json.Start);
                throw new OperationCanceledException("Reading from the pipe was canceled.");
            }

            if (!result.IsCompleted)
            {
                pipe.AdvanceTo(json.Start, json.End);
                continue;
            }

            try
            {
                return Read<T>(WithoutByteOrderMark(json));
            }
            finally
            {
                pipe.AdvanceTo(json.End);
            }
        }
    }

    private static ReadOnlySequence<byte> WithoutByteOrderMark(in ReadOnlySequence<byte> json)
    {
        Span<byte> start = stackalloc byte[(int)Math.Min(json.Length, ByteOrderMark.Length)];
        json.Slice(0, start.Length).CopyTo(start);
        return json.Slice(ByteOrderMark.LengthIn(start));
    }
}
