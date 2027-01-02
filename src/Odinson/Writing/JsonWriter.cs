using System.Buffers;
using System.Buffers.Binary;
using System.Buffers.Text;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Unicode;
using Odinson.Documents;
using Odinson.Formats;
using Odinson.Writing;

namespace Odinson;

/// <summary>Writes JSON as UTF-8 bytes.</summary>
/// <remarks>
/// The methods that begin with Write are for converters and put the commas themselves. Those that begin with Put are for
/// generated code, which knows where commas belong. After an error they do nothing, and the end of the document throws.
/// Only the start of an object or array throws at once if it is nested too deep.
/// </remarks>
public ref struct JsonWriter
{
    private const int MaxDepth = 64;
    internal const int SmallestRequest = 256;

    // Room for every number.
    private const int LongestNumber = 128;

    // Of a string, before it asks for room again.
    private const int LongestPart = 4096;

    private readonly IBufferWriter<byte>? _output;

    // Takes the collections of a large document, which are written later.
    private readonly LaterPlaces? _places;
    private Span<byte> _buffer;
    private int _position;
    private int _depth;
    private JsonWriteError _error;

    // For JsonWriteError.Other only.
    private Exception? _other;

    // Only converters need it, as generated code puts its names and commas itself.
    private Due _due;

    // Only for types that ignore cycles.
    private OpenObjects _open;

    // How deep the converter that writes now was called. Only one value belongs there.
    private int _floor;

    // One bit for each level: whether it is an object that a converter opened and has not closed yet.
    private ulong _objects;

    /// <summary>Writes to an output that grows.</summary>
    internal JsonWriter(IBufferWriter<byte> output) => _output = output ?? throw new ArgumentNullException(nameof(output));

    // Starts in the buffer, so that a small document needs no call through the interface. Belongs together with End(PooledOutput).
    internal JsonWriter(PooledOutput output)
        : this((IBufferWriter<byte>)output) => _buffer = output.GetSpan();

    // For a value inside a document that is written value by value.
    internal JsonWriter(IBufferWriter<byte> output, int depth)
        : this(output) => _depth = depth;

    // For a large document, whose collections are written later.
    internal JsonWriter(PooledOutput output, LaterPlaces places)
        : this(output) => _places = places;

    /// <summary>Writes into a buffer that does not grow.</summary>
    internal JsonWriter(Span<byte> destination) => _buffer = destination;

    /// <summary>Writes the start of an object.</summary>
    public void WriteStartObject() => WriteStart((byte)'{');

    /// <summary>Writes the end of an object.</summary>
    public void WriteEndObject() => WriteEnd((byte)'}');

    /// <summary>Writes the start of an array.</summary>
    public void WriteStartArray() => WriteStart((byte)'[');

    /// <summary>Writes the end of an array.</summary>
    public void WriteEndArray() => WriteEnd((byte)']');

    /// <summary>Writes a member's name. Its value comes next.</summary>
    public void WritePropertyName(scoped ReadOnlySpan<char> name)
    {
        // Nothing is due where the last name has no value yet.
        if (_due == Due.Nothing || !IsInObject)
            Fail(WroteWrong());
        if (_due == Due.Comma)
            PutByte((byte)',');
        PutString(name);
        PutByte((byte)':');
    }

    /// <summary>Writes a string, or null.</summary>
    public void WriteString(string? value)
    {
        BeginValue();
        if (value is null)
            PutRaw("null"u8);
        else
            PutString(value);
        _due = Due.Comma;
    }

    /// <summary>Writes a string.</summary>
    public void WriteString(scoped ReadOnlySpan<char> value)
    {
        BeginValue();
        PutString(value);
        _due = Due.Comma;
    }

    /// <summary>Writes a number.</summary>
    public void WriteNumber(long value)
    {
        BeginValue();
        PutSigned(value);
        _due = Due.Comma;
    }

    /// <summary>Writes a number.</summary>
    public void WriteNumber(ulong value)
    {
        BeginValue();
        PutUnsigned(value);
        _due = Due.Comma;
    }

    /// <summary>Writes a number. NaN and infinity are errors.</summary>
    public void WriteNumber(double value)
    {
        BeginValue();
        PutDouble(value);
        _due = Due.Comma;
    }

    /// <summary>Writes a number. NaN and infinity are errors.</summary>
    public void WriteNumber(float value)
    {
        BeginValue();
        PutSingle(value);
        _due = Due.Comma;
    }

    /// <summary>Writes a number.</summary>
    public void WriteNumber(decimal value)
    {
        BeginValue();
        PutDecimal(value);
        _due = Due.Comma;
    }

    /// <summary>Writes true or false.</summary>
    public void WriteBoolean(bool value)
    {
        BeginValue();
        PutBoolean(value);
        _due = Due.Comma;
    }

    /// <summary>Writes null.</summary>
    public void WriteNull() => AddNull();

    /// <summary>Writes a value of a type with [Json], or null.</summary>
    public void WriteValue<T>(T? value)
        where T : IJson<T>
    {
        if (value is null)
            AddNull();
        else
            value.WriteJson(ref this);
    }

    /// <summary>Comes before a converter's call. The result is for <see cref="EndConverter"/>.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public JsonConverterCall StartConverter()
    {
        var call = new JsonConverterCall(_floor);
        _floor = _depth;
        return call;
    }

    /// <summary>Comes after a converter's call. Stops if it did not write exactly one value.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public void EndConverter(JsonConverterCall call)
    {
        // A comma is due after a whole value only.
        if (_depth != _floor || _due != Due.Comma)
            Fail(WroteWrong());

        // The objects around the value are closed after an error too.
        _depth = _floor;
        _floor = call.Floor;
    }

    /// <summary>Puts bytes that are JSON already. A comma that belongs here is part of them.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public void PutRaw(scoped ReadOnlySpan<byte> json)
    {
        _due = Due.Nothing;
        if (!Reserve(json.Length))
            return;
        json.CopyTo(_buffer[_position..]);
        _position += json.Length;
    }

    /// <summary>Puts the start of an object or array, after a comma if a converter left one due. False after an
    /// error: its content must not be written then, as objects that contain each other never end.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public bool PutStart(byte open)
    {
        // Without this, objects that contain each other would be visited again and again on the way back.
        BeginValue();
        if (_error != JsonWriteError.None)
            return false;
        if (_depth == MaxDepth)
        {
            Fail(JsonWriteError.TooDeep);
            return false;
        }

        _depth++;
        PutByte(open);
        return true;
    }

    /// <summary>The same for a collection. Also false if it is written later. Its method for that comes then.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public bool PutCollectionStart(byte open) => _places is null && PutStart(open);

    /// <summary>Leaves a place for a list if it is written later. After an error it does nothing.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public void PutListLater<T, TWriter>(IEnumerable<T> values)
        where TWriter : IJsonPartWriter<List<T>> => _places?.AddList<T, TWriter>(TakePlace(), values);

    /// <summary>The same for an array.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public void PutArrayLater<T, TWriter>(IEnumerable<T> values)
        where TWriter : IJsonPartWriter<T[]> => _places?.AddArray<T, TWriter>(TakePlace(), values);

    /// <summary>The same for a set.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public void PutSetLater<T, TWriter>(IEnumerable<T> values)
        where TWriter : IJsonPartWriter<HashSet<T>> => _places?.AddSet<T, TWriter>(TakePlace(), values);

    /// <summary>The same for a dictionary.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public void PutDictionaryLater<TKey, T, TWriter>(IEnumerable<KeyValuePair<TKey, T>> values)
        where TKey : notnull
        where TWriter : IJsonPartWriter<Dictionary<TKey, T>> => _places?.AddDictionary<TKey, T, TWriter>(TakePlace(), values);

    /// <summary>Puts the start of this object or collection, or null if it contains itself. False then, and after an error:
    /// its content must not be written. Its end is for <see cref="PutEndOfOpen"/>.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public bool PutStartUnlessOpen(byte open, object value)
    {
        if (_open.Contain(value))
        {
            AddNull();
            return false;
        }

        if (!PutStart(open))
            return false;
        _open.Add(value, _depth);
        return true;
    }

    /// <summary>Whether this object or collection contains the value that is written now.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public readonly bool IsOpen(object value) => _open.Contain(value);

    /// <summary>Puts the end of an object or array that began with <see cref="PutStartUnlessOpen"/>.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public void PutEndOfOpen(byte close)
    {
        _open.Remove(_depth);
        PutEnd(close);
    }

    /// <summary>Puts the end of an object or array.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public void PutEnd(byte close)
    {
        _depth--;
        PutByte(close);
        _due = Due.Comma;
    }

    /// <summary>Puts a string.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public void PutString(scoped ReadOnlySpan<char> text)
    {
        PutByte((byte)'"');
        int copied = SafeText.Copy(text, _buffer[_position..]);
        _position += copied;
        if (copied < text.Length)
            PutRest(text[copied..]);
        PutByte((byte)'"');
    }

    // The rest of a string from a character on that needs an escape or found no room.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private void PutRest(scoped ReadOnlySpan<char> text)
    {
        while (!text.IsEmpty && _error == JsonWriteError.None)
        {
            if (CharacterEscaper.IsSafe(text[0]))
            {
                Reserve(_output is null ? 1 : text.Length);
            }
            else
            {
                // Where the next character is ASCII, as in most European text, there is no row of them.
                int escaped = text.Length > 1 && text[1] > '~' ? CodeUnitEscapes.Write(text, _buffer[_position..]) : 0;
                _position += escaped * CodeUnitEscapes.Length;
                text = text[(escaped == 0 ? PutEscape(text) : escaped)..];
            }

            int copied = SafeText.Copy(text, _buffer[_position..]);
            _position += copied;
            text = text[copied..];
        }
    }

    /// <summary>Puts a string with no more escapes than System.Text.Json's UnsafeRelaxedJsonEscaping.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public void PutRelaxedString(scoped ReadOnlySpan<char> text)
    {
        // Most strings are ASCII from start to end.
        PutByte((byte)'"');
        int copied = text is [< '\x80', ..] ? SafeText.Copy(text, _buffer[_position..]) : 0;
        _position += copied;
        if (copied < text.Length)
            PutRelaxedRest(text[copied..]);
        PutByte((byte)'"');
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void PutRelaxedRest(scoped ReadOnlySpan<char> text)
    {
        while (!text.IsEmpty && _error == JsonWriteError.None)
        {
            int length = Math.Min(text.Length, LongestPart);
            int room = RelaxedText.RoomFor(length);
            if (_output is not null)
                Reserve(room);

            // An output may hand out less than it was asked for, and Copy does not look.
            int read = _buffer.Length - _position < room
                ? PutShortRelaxed(text[..Math.Min(length, RelaxedText.Count)])
                : PutRelaxed(text[..length]);
            text = text[read..];
            if (read < length && !text.IsEmpty && !RelaxedEscaper.IsPlain(text[0]))
                text = text[PutRelaxedEscape(text)..];
        }
    }

    /// <summary>The same for a string or null.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public void PutRelaxedStringOrNull(string? text)
    {
        if (text is null)
            PutRaw("null"u8);
        else
            PutRelaxedString(text);
    }

    private int PutRelaxed(scoped ReadOnlySpan<char> text)
    {
        int read = RelaxedText.Copy(text, ref _buffer[_position], out int written);
        _position += written;
        return read;
    }

    // Near the end of a buffer that does not grow: what is written must fit, and no more.
    private int PutShortRelaxed(scoped ReadOnlySpan<char> text)
    {
        Span<byte> bytes = stackalloc byte[RelaxedText.RoomFor(RelaxedText.Count)];
        int read = RelaxedText.Copy(text, ref bytes[0], out int written);
        PutRaw(bytes[..written]);
        return read;
    }

    private int PutRelaxedEscape(scoped ReadOnlySpan<char> text)
    {
        Span<byte> escape = stackalloc byte[CharacterEscaper.MaxLength];
        int read = RelaxedEscaper.Escape(text, escape, out int length);
        PutRaw(escape[..length]);
        return read;
    }

    /// <summary>Puts a string or null.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public void PutStringOrNull(string? text)
    {
        if (text is null)
            PutRaw("null"u8);
        else
            PutString(text);
    }

    /// <summary>Puts an integer.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public void PutSigned(long value)
    {
        // After Grow from the start, not in a loop: compilers move work out of a loop to before it, where every number pays.
        if (Utf8Formatter.TryFormat(value, _buffer[_position..], out int length))
            _position += length;
        else if (Grow(LongestNumber))
            PutSigned(value);
    }

    /// <summary>Puts an integer.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public void PutUnsigned(ulong value)
    {
        if (Utf8Formatter.TryFormat(value, _buffer[_position..], out int length))
            _position += length;
        else if (Grow(LongestNumber))
            PutUnsigned(value);
    }

    /// <summary>Puts a number of double precision.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public void PutDouble(double value)
    {
        if (!double.IsFinite(value))
        {
            Fail(JsonWriteError.NotFinite);
            return;
        }

        if (Utf8Formatter.TryFormat(value, _buffer[_position..], out int length))
            _position += length;
        else if (Grow(LongestNumber))
            PutDouble(value);
    }

    /// <summary>Puts a number of single precision.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public void PutSingle(float value)
    {
        if (!float.IsFinite(value))
        {
            Fail(JsonWriteError.NotFinite);
            return;
        }

        if (Utf8Formatter.TryFormat(value, _buffer[_position..], out int length))
            _position += length;
        else if (Grow(LongestNumber))
            PutSingle(value);
    }

    /// <summary>Puts a decimal number.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public void PutDecimal(decimal value)
    {
        if (ShortDecimalFormatter.TryFormat(value, out ulong text, out int shortLength))
        {
            PutShort(text, shortLength);
            return;
        }

        if (Utf8Formatter.TryFormat(value, _buffer[_position..], out int length))
            _position += length;
        else if (Grow(LongestNumber))
            PutDecimal(value);
    }

    /// <summary>Puts true or false.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public void PutBoolean(bool value) => PutRaw(value ? "true"u8 : "false"u8);

    /// <summary>Hands the rest to the output. Throws if there was an error.</summary>
    internal void End()
    {
        if (_error != JsonWriteError.None)
            JsonWriteErrors.Throw(_error, _other);
        HandOver();
        _buffer = default;
    }

    // The same for an output that the writer started in.
    internal void End(PooledOutput output)
    {
        if (_error != JsonWriteError.None)
            JsonWriteErrors.Throw(_error, _other);
        output.Advance(_position);
        _position = 0;
        _buffer = default;
    }

    /// <summary>The number of bytes written into a buffer that does not grow. False if it was too small.</summary>
    internal readonly bool TryEnd(out int bytesWritten)
    {
        bytesWritten = _position;
        if (_error is not (JsonWriteError.None or JsonWriteError.BufferTooSmall))
            JsonWriteErrors.Throw(_error, _other);
        return _error == JsonWriteError.None;
    }

    // Up to eight bytes, the first of them in the lowest byte of text.
    private void PutShort(ulong text, int length)
    {
        if (BinaryPrimitives.TryWriteUInt64LittleEndian(_buffer[_position..], text))
        {
            _position += length;
            return;
        }

        Span<byte> bytes = stackalloc byte[sizeof(ulong)];
        BinaryPrimitives.WriteUInt64LittleEndian(bytes, text);
        PutRaw(bytes[..length]);
    }

    private int PutEscape(scoped ReadOnlySpan<char> text)
    {
        int read, length;
        if (_buffer.Length - _position >= CharacterEscaper.MaxLength)
        {
            read = CharacterEscaper.Escape(text, _buffer[_position..], out length);
            _position += length;
            return read;
        }

        Span<byte> escape = stackalloc byte[CharacterEscaper.MaxLength];
        read = CharacterEscaper.Escape(text, escape, out length);
        PutRaw(escape[..length]);
        return read;
    }

    // A converter does not learn of an error and goes on. So the depth counts on, or converters that call each other for
    // values that contain each other would never end.
    private void WriteStart(byte open)
    {
        if (!PutStart(open) && ++_depth > MaxDepth)
            JsonWriteErrors.Throw(JsonWriteError.TooDeep);
        if (open != '{')
            return;
        _objects |= Level;
        _due = Due.Name;
    }

    // A converter can only close what it opened.
    private void WriteEnd(byte close)
    {
        if (_depth == _floor)
        {
            Fail(WroteWrong());
            return;
        }

        // In an object nothing is due only after a name.
        if (IsInObject != (close == '}') || (close == '}' && _due == Due.Nothing))
            Fail(WroteWrong());
        _objects &= ~Level;
        PutEnd(close);
    }

    // The bit of the innermost level.
    private readonly ulong Level => 1UL << (_depth - 1);

    private readonly bool IsInObject => _depth > _floor && (_objects & Level) != 0;

    private LaterPlaces.Place TakePlace()
    {
        BeginValue();
        _due = Due.Comma;
        return new LaterPlaces.Place(_position, _depth);
    }

    private void AddNull()
    {
        BeginValue();
        PutRaw("null"u8);
        _due = Due.Comma;
    }

    // A value that is JSON already.
    internal void WriteRaw(scoped ReadOnlySpan<byte> json)
    {
        BeginValue();
        PutRaw(json);
        _due = Due.Comma;
    }

    // A string from its UTF-8, which may be wrong.
    internal void WriteUtf8(scoped ReadOnlySpan<byte> text)
    {
        BeginValue();
        if (CharacterEscaper.AreSafe(text))
        {
            PutByte((byte)'"');
            PutRaw(text);
            PutByte((byte)'"');
        }
        else if (Utf8.IsValid(text))
        {
            PutString(Encoding.UTF8.GetString(text));
        }
        else
        {
            Fail(new JsonException("A JsonAny holds text that is not valid UTF-8 or half of a surrogate pair."));
        }

        _due = Due.Comma;
    }

    private void BeginValue()
    {
        if (_due != Due.Nothing)
            Separate();
    }

    // A converter's second value, or one without a name in its object, is an error. Inlined, it would slow every start of an
    // object.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private void Separate()
    {
        if (_depth == _floor || IsInObject)
            Fail(WroteWrong());
        else
            PutByte((byte)',');
    }

    private void PutByte(byte value)
    {
        if (Reserve(1))
            _buffer[_position++] = value;
        _due = Due.Nothing;
    }

    private bool Reserve(int length) => _buffer.Length - _position >= length || Grow(length);

    // Rare, so its code stays out of the methods that write.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private bool Grow(int length)
    {
        if (_error != JsonWriteError.None)
            return false;
        if (_output is null)
        {
            Fail(JsonWriteError.BufferTooSmall);
            return false;
        }

        HandOver();
        _buffer = _output.GetSpan(Math.Max(length, SmallestRequest));
        return true;
    }

    // The bracket that was put last.
    internal void TakeBack() => _position--;

    /// <summary>Comes before a value that perhaps can't be read from a second time.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public readonly void KeepAll() => (_output as PooledOutput)?.KeepAll();

    // Some outputs take nothing back, not even no bytes, before they have handed out a buffer.
    private void HandOver()
    {
        if (_position > 0)
            _output?.Advance(_position);
        _position = 0;
    }

    /// <summary>Stops at an object of a derived type that is not listed.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public void FailKind() => Fail(new NotSupportedException("The object is of a type that is not in the list of derived types."));

    private static JsonException WroteWrong() => new("The converter wrote too much or not enough.");

    internal void Fail(Exception other)
    {
        if (_error == JsonWriteError.None)
            _other = other;
        Fail(JsonWriteError.Other);
    }

    // Without a buffer every further call stops at once.
    internal void Fail(JsonWriteError error)
    {
        if (_error == JsonWriteError.None)
            _error = error;
        _buffer = default;
        _position = 0;
    }

    // What must come before the next value.
    private enum Due : byte
    {
        Nothing,

        // And in an object a name after it.
        Comma,
        Name,
    }
}
