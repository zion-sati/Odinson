namespace Odinson.Documents;

// For a piece of a large collection: the collection itself, so that the elements go into it at once. The piece has the first
// bracket of what is read, so the first one that asks gets it.
internal sealed class StartedCollection(object collection) : LargeValues
{
    private object? _collection = collection;

    public override object? CollectionAt(int position)
    {
        object? collection = _collection;
        _collection = null;
        return collection;
    }
}
