using System.Runtime.ExceptionServices;
using System.Text.Json;
using Odinson.Reading;

namespace Odinson.Documents;

// Reads a document that is larger than its buffer. A large collection is cut behind its last complete element in the buffer, and
// that piece is read as a small document. The rest goes to the front, and the next bytes come behind it. What is not in a large
// collection goes to the outline, which is read at the end. A collection or object that fills the whole buffer is opened itself.
// If its type can't be read in pieces, the outline takes what there is of it. For one element that is too large the buffer grows.
internal sealed class PieceInput
{
    private readonly JsonPieces _root;
    private byte[] _bytes;

    // What is not read yet. Once an object or array is open, there is always a byte before it, for the bracket of a piece.
    private int _start;
    private int _end;

    // Where that stands in the document.
    private long _line;
    private long _column;

    // How many bytes are still to come, as far as the stream knows. Only a hint.
    private long _announced;

    private bool _isStarted;
    private bool _isAtEnd;

    // The innermost open object or array, and how many are open.
    private JsonPieces? _open;
    private int _depth;

    // Whether a value in it that was read in pieces has just ended. A comma or the end comes next.
    private bool _isBehindValue;

    // Whether the outline already has the beginning of what comes next.
    private bool _isInMember;

    private readonly InputOutline _outline = new();

    // Whether the document is wrong somewhere in the outline. Its reader says where.
    private bool _isBroken;

    // What stopped the reading of a collection. Something before it may be wrong too, which only the outline's reader finds.
    private ExceptionDispatchInfo? _failure;

    public PieceInput(JsonPieces root, int size, ReadOnlySpan<byte> start, long announced)
    {
        _root = root;
        _announced = announced;
        _bytes = GC.AllocateUninitializedArray<byte>(Math.Max(size, start.Length + 1));
        start.CopyTo(_bytes);
        _end = start.Length;
    }

    private bool IsStopped => _isBroken || _failure is not null;

    // Room for at least one more byte. None if nothing more is wanted, as the document is wrong.
    public Memory<byte> GetFree()
    {
        if (_end == _bytes.Length)
            ReadOn();
        return IsStopped ? default : _bytes.AsMemory(_end);
    }

    public void Fill(int count)
    {
        _end += count;
        _announced -= count;
    }

    // For what is left after the last byte: the whole document if it fits the buffer, and else the outline.
    public JsonReader Finish()
    {
        _isAtEnd = true;
        if (_isStarted && !IsStopped)
            ReadOn();
        if (_isStarted)
            _bytes = [];
        return _isStarted ? new JsonReader(_outline.Text, 0, _outline) : new JsonReader(ByteOrderMark.Skip(_bytes.AsSpan(0, _end)));
    }

    // Comes when that was read, and throws the document's first error.
    public void Check(in JsonReader reader)
    {
        // An outline that ends too early has an error at its end, which is none of the document.
        if (_failure is not null && (!reader.Failed || reader.ErrorPosition == _outline.Text.Length))
            _failure.Throw();
        if (_isBroken && !reader.Failed)
            _outline.Throw(JsonError.UnexpectedEnd, _outline.Text.Length, null);
    }

    private void ReadOn()
    {
        try
        {
            if (_isAtEnd)
                ReadPieces();
            else
                MakeRoom();
        }
        catch (Exception exception)
        {
            _failure = ExceptionDispatchInfo.Capture(exception);
        }
    }

    private void MakeRoom()
    {
        if (!_isStarted && !TryStart())
        {
            Grow();
            return;
        }

        while (true)
        {
            ReadPieces();
            if (_isBroken || TryMove())
                return;
            if (!TryOpen() && !TryKeepSeen())
            {
                Grow();
                return;
            }
        }
    }

    private bool TryStart()
    {
        int first = ByteOrderMark.LengthIn(_bytes.AsSpan(0, _end));
        int start = FindNext(first);
        if (start == _end || _bytes[start] != _root.Opening)
            return false;
        _isStarted = true;
        _start = first;
        Pass(start - first);
        Enter(_root);
        return true;
    }

    // The rest to the front.
    private bool TryMove()
    {
        int first = _start - 1;
        if (first == 0)
            return false;
        _bytes.AsSpan(first, _end - first).CopyTo(_bytes);
        _start = 1;
        _end -= first;
        return true;
    }

    private void Grow()
    {
        if (_bytes.Length == Array.MaxLength)
            throw new InsufficientMemoryException("A single value of the JSON is larger than an array can be.");
        byte[] larger = GC.AllocateUninitializedArray<byte>((int)Math.Min(2L * _bytes.Length, Array.MaxLength));
        _bytes.AsSpan(0, _end).CopyTo(larger);
        _bytes = larger;
    }

    // All that is complete.
    private void ReadPieces()
    {
        while (_open is { } open)
        {
            if (_isBehindValue && !TryPassComma())
                return;
            PieceScanner seen = open.Scanner.Scan(_bytes.AsSpan(_start, _end - _start));
            if (seen.End != PieceScanner.NotFound)
            {
                ReadPiece(open, seen.End, isLast: true);
                Leave(open);
                continue;
            }

            int comma = FindCut(seen);
            if (comma == PieceScanner.NotFound && !_isAtEnd)
                return;

            // The reader says what is wrong with a document that ends here, and with a comma that has nothing before it.
            if (comma == PieceScanner.NotFound || (!_isInMember && FindNext(_start) == _start + comma))
            {
                Break(open);
                return;
            }

            ReadPiece(open, comma, isLast: false);
            int count = open.Scanner.Cut(seen, comma);
            if (open is JsonCollectionPieces collection)
                collection.Count += count;
        }

        if (FindNext(_start) != _end)
            Break(null);
        Pass(_end - _start);
    }

    // The last comma with a value behind it. Without one the reader has to see it: it knows what its type expects there.
    private int FindCut(in PieceScanner scanner) => scanner.LastComma != PieceScanner.NotFound && IsValueAt(FindNext(_start + scanner.LastComma + 1)) ? scanner.LastComma : scanner.CommaBefore;

    private bool IsValueAt(int position) => position < _end && _bytes[position] is not ((byte)',' or (byte)'}' or (byte)']');

    // Goes past the comma after a value. At the end of the object there is none.
    private bool TryPassComma()
    {
        int next = FindNext(_start);
        if (next == _end && !_isAtEnd)
            return false;
        if (next < _end && _bytes[next] == ',')
        {
            int value = FindNext(next + 1);
            if (value == _end && !_isAtEnd)
                return false;
            next = IsValueAt(value) ? next + 1 : _end;
        }
        else if (next == _end || _bytes[next] != _open!.Closing)
        {
            next = _end;
        }

        _isBehindValue = false;
        Keep(next - _start);
        _isBroken = next == _end;
        return !_isBroken;
    }

    // The value that comes next is larger than the buffer.
    private bool TryOpen()
    {
        if (_open is not JsonObjectPieces open || _isBehindValue || _isInMember)
            return false;
        _bytes[_start - 1] = open.Opening;
        var reader = new JsonReader(_bytes.AsSpan(_start - 1, _end - _start + 1), _depth - 1);
        if (!reader.StartObject() || open.Start(reader.ReadName()) is not { } value || !reader.IsAt(value.Opening) || reader.IsDeepest)
            return false;
        Keep(reader.Position - 1);
        Enter(value);
        return true;
    }

    // The beginning of a long member that has no piece of its own. All that it can do for the document is in its text.
    private bool TryKeepSeen()
    {
        if (_open is not JsonObjectPieces open || _isBehindValue)
            return false;
        int count = open.Scanner.Forget();
        if (count == 0)
            return false;

        // The rest of the document may all be the same long string.
        _outline.Reserve(_end - _start + _announced);
        Keep(count);
        _isInMember = true;
        return true;
    }

    // From its bracket.
    private void Enter(JsonPieces value)
    {
        value.Parent = _open;
        _open = value;
        _depth++;
        if (value is JsonObjectPieces)
            Keep(1);
        else
            Pass(1);
    }

    private void Leave(JsonPieces value)
    {
        if (value is JsonCollectionPieces collection)
            _outline.Add(collection);
        _open = value.Parent;
        _depth--;
        if (_open is null)
            return;
        _open.Scanner = new PieceScanner();
        _isBehindValue = true;
    }

    // length counts up to the comma or bracket behind the piece.
    private void ReadPiece(JsonPieces open, int length, bool isLast)
    {
        if (open is not JsonCollectionPieces collection)
        {
            Keep(length + 1);
            _isInMember = false;
            return;
        }

        Span<byte> json = _bytes.AsSpan(_start - 1, length + 2);
        if (!isLast)
            json[^1] = open.Closing;
        Read(collection, json);
        Pass(length + 1);
    }

    private void Read(JsonCollectionPieces collection, Span<byte> json)
    {
        json[0] = collection.Opening;
        var reader = new JsonReader(json, _depth - 1, collection.Started);
        try
        {
            collection.Read(ref reader);
        }
        catch (JsonException) when (reader.Failed)
        {
            // A converter stopped at an error, which only knows its place inside this piece.
            Throw(collection, ref reader);
        }

        reader.ExpectEnd();
        if (!reader.Failed)
            return;
        if (collection is { Opening: (byte)'{', Count: > 0 })
            reader.MoveErrorInFirstName(FindNext(_start) - _start + 1);
        Throw(collection, ref reader);
    }

    // The outline ends where the collection begins, so it says which one it is.
    private void Throw(JsonCollectionPieces collection, ref JsonReader reader) =>
        reader.EndInside(new JsonOrigin(_line, _column - 1, null) { Path = JsonPath.Find(_outline.Text), Before = collection.Count });

    // The rest is wrong, or the document ends too early.
    private void Break(JsonPieces? open)
    {
        if (open is JsonCollectionPieces collection)
            Read(collection, _bytes.AsSpan(_start - 1, _end - _start + 1));
        Keep(_end - _start);
        _isBroken = true;
    }

    // Goes past bytes that belong to the outline.
    private void Keep(int count)
    {
        _outline.Add(_bytes.AsSpan(_start, count), _line, _column);
        Pass(count);
    }

    // The next byte that is not white space, or the end.
    private int FindNext(int position)
    {
        WhiteSpace.Skip(_bytes.AsSpan(0, _end), ref position);
        return position;
    }

    private void Pass(int count)
    {
        TextPlace.Pass(_bytes.AsSpan(_start, count), ref _line, ref _column);
        _start += count;
    }
}
