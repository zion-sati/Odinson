using System.ComponentModel;

namespace Odinson.Documents;

/// <summary>For generated code: an object or array that is larger than the buffer and so is read in pieces.</summary>
/// <param name="isObject">Whether it stands in braces.</param>
[EditorBrowsable(EditorBrowsableState.Never)]
public abstract class JsonPieces(bool isObject)
{
    internal byte Opening => isObject ? (byte)'{' : (byte)'[';

    internal byte Closing => isObject ? (byte)'}' : (byte)']';

    internal JsonPieces? Parent { get; set; }

    internal PieceScanner Scanner = new();

    /// <summary>Begins a value of a type that reads itself. Null if it can only be read as a whole.</summary>
    public static JsonPieces? Of<T>()
        where T : IJson<T> => T.StartPieces();
}

/// <summary>For generated code: begins a member's value in pieces. Null if it can only be read as a whole.</summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public delegate JsonPieces? JsonMemberStart(ReadOnlySpan<byte> name);

/// <summary>For generated code: an object in pieces. What is large in it are its collections. All the rest is kept as it stands
/// until the document ends, and is then read like any other.</summary>
/// <param name="start">Begins a member's value.</param>
[EditorBrowsable(EditorBrowsableState.Never)]
public sealed class JsonObjectPieces(JsonMemberStart start) : JsonPieces(isObject: true)
{
    internal JsonPieces? Start(ReadOnlySpan<byte> name) => start(name);
}
