namespace Odinson.Documents;

// Takes the collections of a large document, which are written later. Abstract, so that a program that never writes a document
// in parts doesn't contain what that takes.
internal abstract class LaterPlaces
{
    public abstract void AddList<T, TWriter>(Place place, IEnumerable<T> values)
        where TWriter : IJsonPartWriter<List<T>>;

    public abstract void AddArray<T, TWriter>(Place place, IEnumerable<T> values)
        where TWriter : IJsonPartWriter<T[]>;

    public abstract void AddSet<T, TWriter>(Place place, IEnumerable<T> values)
        where TWriter : IJsonPartWriter<HashSet<T>>;

    public abstract void AddDictionary<TKey, T, TWriter>(Place place, IEnumerable<KeyValuePair<TKey, T>> values)
        where TKey : notnull
        where TWriter : IJsonPartWriter<Dictionary<TKey, T>>;

    // How many bytes the writer has in its buffer before it, and how many objects are around it.
    internal readonly record struct Place(int Position, int Depth);
}
