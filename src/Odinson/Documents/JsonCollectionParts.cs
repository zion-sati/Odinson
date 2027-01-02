namespace Odinson.Documents;

// A collection of a large document, which is written a part at a time, so that each part can be sent before the next one is
// written.
internal abstract class JsonCollectionParts : IDisposable
{
    // Comes after the end or an error.
    public virtual void Dispose() => GC.SuppressFinalize(this);

    // Writes some more elements. False if they were the last.
    public abstract bool Write(PooledOutput output, int depth);
}

// The same for elements of one type. A part is a small collection, which is written like any other.
internal abstract class JsonCollectionParts<T>(IEnumerable<T> values) : JsonCollectionParts
{
    // Most of what is written at once should be no more than this, and no part has more elements, however small the first ones are.
    private const int UsualSize = 8 * 1024;
    private const int MostElements = 64;

    private IEnumerator<T>? _values;
    private int _count = 1;

    public override void Dispose()
    {
        _values?.Dispose();
        base.Dispose();
    }

    public override bool Write(PooledOutput output, int depth)
    {
        bool isFirst = _values is null;
        _values ??= values.GetEnumerator();
        bool more = !isFirst || _values.MoveNext();
        for (int i = 0; more && i < _count && TryAdd(_values.Current); i++)
            more = _values.MoveNext();

        // A part has brackets of its own. Only the first and the last one are the collection's.
        int before = output.Length;
        var writer = new JsonWriter(output, depth);
        WriteAdded(ref writer);
        if (more)
            writer.TakeBack();
        writer.End();

        // By its place, as the output may have changed its buffer for a long element.
        if (!isFirst)
            output.Replace(before, (byte)',');
        int length = output.Length - before;
        _count = length > UsualSize ? 1 : Math.Min(2 * _count, MostElements);
        return more;
    }

    // Takes an element into the next part. False if that has an equal one, which this collection tells apart.
    public abstract bool TryAdd(T value);

    // Writes the part and begins a new one.
    public abstract void WriteAdded(ref JsonWriter writer);
}

// Writes a part.
internal delegate void JsonPartWriter<in T>(ref JsonWriter writer, T values);

internal sealed class JsonListParts<T>(IEnumerable<T> values, JsonPartWriter<List<T>> write) : JsonCollectionParts<T>(values)
{
    private readonly List<T> _part = [];

    public override bool TryAdd(T value)
    {
        _part.Add(value);
        return true;
    }

    public override void WriteAdded(ref JsonWriter writer)
    {
        write(ref writer, _part);
        _part.Clear();
    }
}

internal sealed class JsonArrayParts<T>(IEnumerable<T> values, JsonPartWriter<T[]> write) : JsonCollectionParts<T>(values)
{
    private readonly List<T> _part = [];

    public override bool TryAdd(T value)
    {
        _part.Add(value);
        return true;
    }

    public override void WriteAdded(ref JsonWriter writer)
    {
        write(ref writer, _part.ToArray());
        _part.Clear();
    }
}

internal sealed class JsonSetParts<T>(IEnumerable<T> values, JsonPartWriter<HashSet<T>> write) : JsonCollectionParts<T>(values)
{
    private readonly HashSet<T> _part = [];

    public override bool TryAdd(T value) => _part.Add(value);

    public override void WriteAdded(ref JsonWriter writer)
    {
        write(ref writer, _part);
        _part.Clear();
    }
}

internal sealed class JsonDictionaryParts<TKey, T>(IEnumerable<KeyValuePair<TKey, T>> values, JsonPartWriter<Dictionary<TKey, T>> write) : JsonCollectionParts<KeyValuePair<TKey, T>>(values)
    where TKey : notnull
{
    private readonly Dictionary<TKey, T> _part = [];

    public override bool TryAdd(KeyValuePair<TKey, T> value) => _part.TryAdd(value.Key, value.Value);

    public override void WriteAdded(ref JsonWriter writer)
    {
        write(ref writer, _part);
        _part.Clear();
    }
}
