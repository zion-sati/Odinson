using System.Diagnostics.CodeAnalysis;
using Odinson.Reading;

namespace Odinson.Documents;

// A large document with an empty collection in the place of each large one, which was read before. So the outline is small and
// is read like any other document, and the generated code asks for the large collections when it comes to their places.
internal sealed class InputOutline : LargeValues
{
    private const int SmallestRoom = 256;

    private byte[] _text = [];
    private int _length;
    private Part? _lastPart;
    private Collection? _next;
    private Collection? _last;

    public ReadOnlySpan<byte> Text => _text.AsSpan(0, _length);

    // Text of the document, which stands there at this line and column.
    public void Add(ReadOnlySpan<byte> text, long line, long column)
    {
        _lastPart = new Part(_length, line, column, _lastPart);
        Append(text);
    }

    // Makes room for so many more bytes at once.
    public void Reserve(long count)
    {
        if (count > _text.Length - _length)
            Resize(_length + count);
    }

    public void Add(JsonCollectionPieces collection)
    {
        Append([collection.Opening, collection.Closing]);
        var added = new Collection(_length, collection.Finish());
        if (_last is null)
            _next = added;
        else
            _last.Next = added;
        _last = added;
    }

    // The reader comes to the places one after the other. What the document itself
    // has there can't be mistaken for one, as only the position counts.
    public override object? CollectionAt(int position)
    {
        while (_next is not null && _next.End < position)
            _next = _next.Next;
        return _next?.End == position ? _next.Value : null;
    }

    [DoesNotReturn]
    public override void Throw(JsonError error, int position, JsonFault? fault)
    {
        Part? part = _lastPart;
        while (part is not null && part.Start > position)
            part = part.Before;
        JsonErrors.ThrowInside(part is null ? default : new JsonOrigin(part.Line, part.Column, null) { Start = part.Start }, Text, error, position, fault);
    }

    private void Append(ReadOnlySpan<byte> text)
    {
        int length = checked(_length + text.Length);
        if (length > _text.Length)
            Resize(Math.Max(2L * _text.Length, length + (long)SmallestRoom));
        text.CopyTo(_text.AsSpan(_length));
        _length = length;
    }

    private void Resize(long size)
    {
        byte[] larger = GC.AllocateUninitializedArray<byte>((int)Math.Min(size, Array.MaxLength));
        Text.CopyTo(larger);
        _text = larger;
    }

    private sealed class Part(int start, long line, long column, Part? before)
    {
        public int Start => start;

        public long Line => line;

        public long Column => column;

        public Part? Before => before;
    }

    private sealed class Collection(int end, object value)
    {
        public int End => end;

        public object Value => value;

        public Collection? Next { get; set; }
    }
}
