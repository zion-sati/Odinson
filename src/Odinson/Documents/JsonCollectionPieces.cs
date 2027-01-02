using System.ComponentModel;

namespace Odinson.Documents;

/// <summary>For generated code: a collection in pieces. Each piece is a small collection of its own.</summary>
/// <param name="isObject">Whether it stands in braces.</param>
[EditorBrowsable(EditorBrowsableState.Never)]
public abstract class JsonCollectionPieces(bool isObject) : JsonPieces(isObject)
{
    // How many elements were read.
    internal int Count { get; set; }

    // For the next piece: what the generated code adds its elements to. Null if the piece becomes a collection of its own.
    internal virtual LargeValues? Started => null;

    // Reads some elements.
    internal abstract void Read(ref JsonReader reader);

    // All elements together. Comes once, after the last one.
    internal abstract object Finish();
}

/// <summary>For generated code: reads a value that is not null.</summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public delegate T JsonPieceReader<out T>(ref JsonReader reader);

/// <summary>For generated code: a list in pieces.</summary>
/// <param name="read">Reads some of the elements.</param>
[EditorBrowsable(EditorBrowsableState.Never)]
public sealed class JsonListPieces<T>(JsonPieceReader<IEnumerable<T>> read) : JsonCollectionPieces(isObject: false)
{
    private readonly List<T> _values = [];

    internal override object Finish() => _values;

    internal override void Read(ref JsonReader reader) => _values.AddRange(read(ref reader));
}

/// <summary>For generated code: an array in pieces.</summary>
/// <param name="read">Reads some of the elements.</param>
[EditorBrowsable(EditorBrowsableState.Never)]
public sealed class JsonArrayPieces<T>(JsonPieceReader<T[]> read) : JsonCollectionPieces(isObject: false)
{
    private readonly List<T> _values = [];

    internal override object Finish() => _values.ToArray();

    internal override void Read(ref JsonReader reader) => _values.AddRange(read(ref reader));
}

/// <summary>For generated code: a set in pieces.</summary>
/// <param name="read">Reads some of the elements.</param>
[EditorBrowsable(EditorBrowsableState.Never)]
public sealed class JsonSetPieces<T>(JsonPieceReader<IEnumerable<T>> read) : JsonCollectionPieces(isObject: false)
{
    private readonly HashSet<T> _values = [];

    internal override object Finish() => _values;

    internal override LargeValues Started => new StartedCollection(_values);

    internal override void Read(ref JsonReader reader) => read(ref reader);
}

/// <summary>For generated code: a dictionary in pieces.</summary>
/// <param name="read">Reads some of the members.</param>
[EditorBrowsable(EditorBrowsableState.Never)]
public sealed class JsonDictionaryPieces<TKey, T>(JsonPieceReader<IEnumerable<KeyValuePair<TKey, T>>> read) : JsonCollectionPieces(isObject: true)
    where TKey : notnull
{
    private readonly Dictionary<TKey, T> _values = [];

    internal override object Finish() => _values;

    internal override LargeValues Started => new StartedCollection(_values);

    internal override void Read(ref JsonReader reader) => read(ref reader);
}
