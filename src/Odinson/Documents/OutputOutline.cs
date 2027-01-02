namespace Odinson.Documents;

// Where the collections of a large document belong in the text without them.
internal sealed class OutputOutline(PooledOutput text) : LaterPlaces
{
    private Gap? _last;

    public Gap? First { get; private set; }

    public override void AddList<T, TWriter>(Place place, IEnumerable<T> values) => Add(place, new JsonListParts<T>(values, TWriter.Write));

    public override void AddArray<T, TWriter>(Place place, IEnumerable<T> values) => Add(place, new JsonArrayParts<T>(values, TWriter.Write));

    public override void AddSet<T, TWriter>(Place place, IEnumerable<T> values) => Add(place, new JsonSetParts<T>(values, TWriter.Write));

    public override void AddDictionary<TKey, T, TWriter>(Place place, IEnumerable<KeyValuePair<TKey, T>> values) => Add(place, new JsonDictionaryParts<TKey, T>(values, TWriter.Write));

    private void Add(Place place, JsonCollectionParts collection)
    {
        var gap = new Gap(collection, text.Length + place.Position, place.Depth);
        if (_last is null)
            First = gap;
        else
            _last.Next = gap;
        _last = gap;
    }

    // A collection's place in the text, and the next one's.
    internal sealed class Gap(JsonCollectionParts collection, int position, int depth)
    {
        public JsonCollectionParts Collection => collection;

        public int Position => position;

        public int Depth => depth;

        public Gap? Next { get; set; }
    }
}
