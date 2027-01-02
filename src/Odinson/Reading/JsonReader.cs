using System.Buffers.Text;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using Odinson.Documents;
using Odinson.Reading;

namespace Odinson;

/// <summary>Reads JSON from UTF-8 bytes, one value after another.</summary>
/// <remarks>
/// The methods that begin with Get are for converters and throw at the first error. The others are for generated code:
/// they never throw. After an error they return default values at once, and <see cref="End"/> throws.
/// </remarks>
public ref partial struct JsonReader
{
    private const int MaxDepth = 64;

    private readonly ReadOnlySpan<byte> _json;

    // Of a large document: what was read before the rest.
    private readonly LargeValues? _large;
    private ReadOnlySpan<byte> _name;
    private int _position;
    private int _depth;
    private JsonError _error;
    private int _errorPosition;

    // Whether the walker may look for members. Where it finds a fault, the reader goes on alone, or each step would look again.
    private bool _isWalkable = true;

    // Whether there was white space before. Without it, none is looked for before each name.
    private bool _hasSpace;

    // For an error whose text says more than its kind.
    private JsonFault? _fault;

    // How deep the converter that reads now was called. It can't leave the object or array around its value.
    private int _floor;

    // Where the last string began, for an error that is found after reading it.
    private int _valueStart;

    /// <summary>Starts at the first byte of a document.</summary>
    internal JsonReader(ReadOnlySpan<byte> utf8Json) => _json = utf8Json;

    // For a value inside a document that is read value by value.
    internal JsonReader(ReadOnlySpan<byte> utf8Json, int depth, int position = 0)
    {
        _json = utf8Json;
        _depth = depth;
        _position = position;
    }

    internal JsonReader(ReadOnlySpan<byte> utf8Json, int depth, LargeValues? large)
    {
        _json = utf8Json;
        _depth = depth;
        _large = large;
    }

    internal readonly JsonError Error => _error;

    internal readonly int ErrorPosition => _errorPosition;

    internal readonly int Position => _position;

    /// <summary>Whether reading has stopped at an error.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public readonly bool Failed => _error != JsonError.None;

    /// <summary>Reads the start of an object. False if it has no members.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public bool StartObject() => Open((byte)'{', (byte)'}');

    /// <summary>Goes to the next member of an object. False at its end.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public bool NextMember() => Next((byte)'}');

    /// <summary>Whether a member's value was read and ends here: a comma or the object's end comes next, which is not read.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public bool EndMember()
    {
        if (Peek() is not (',' or '}'))
            FailHere();
        return !Failed;
    }

    /// <summary>Reads exactly these bytes: a name in quotes with its colon, and the comma before it if there is one. Otherwise reads nothing.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public bool TryReadName(ReadOnlySpan<byte> name)
    {
        if (!_json[_position..].StartsWith(name))
            return _hasSpace && TryReadIndentedName(name);
        _position += name.Length;
        return true;
    }

    // The same with white space after the comma.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private bool TryReadIndentedName(ReadOnlySpan<byte> name)
    {
        if (!TryFindIndentedName(name, out int position) || !_json[position..].StartsWith(name[1..]))
            return false;
        PassName(position + name.Length - 1);
        return true;
    }

    /// <summary>The same as <see cref="TryReadName"/>, whatever the case of the letters. The bytes are ASCII.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public bool TryReadNameInAnyCase(ReadOnlySpan<byte> name)
    {
        // Mostly it has the same case, which is quicker to see.
        ReadOnlySpan<byte> rest = _json[_position..];
        if (!rest.StartsWith(name) && !AnyCase.StartsWith(rest, name))
            return _hasSpace && TryReadIndentedNameInAnyCase(name);
        _position += name.Length;
        return true;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private bool TryReadIndentedNameInAnyCase(ReadOnlySpan<byte> name)
    {
        if (!TryFindIndentedName(name, out int position) || !AnyCase.StartsWith(_json[position..], name[1..]))
            return false;
        PassName(position + name.Length - 1);
        return true;
    }

    // Where the name after a comma and white space begins.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private readonly bool TryFindIndentedName(ReadOnlySpan<byte> name, out int position)
    {
        ReadOnlySpan<byte> json = _json;
        position = _position;
        if (name[0] != ',' || json.Length - position < 2 || json[position] != ',' || json[position + 1] > ' ')
            return false;
        position++;
        WhiteSpace.Skip(json, ref position);
        return true;
    }

    // The one space after the colon goes along.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void PassName(int end)
    {
        ReadOnlySpan<byte> json = _json;
        _position = end < json.Length && json[end] == ' ' ? end + 1 : end;
    }

    /// <summary>Reads the start of an array. False if it has no elements.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public bool StartArray() => Open((byte)'[', (byte)']');

    /// <summary>After the start of a collection: the large one of which this is a piece, or that stands here and was read before. Otherwise null.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public readonly T? GetLarge<T>()
        where T : class => _large?.CollectionAt(_position) as T;

    /// <summary>Goes to the next element of an array. False at its end.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public bool NextElement() => Next((byte)']');

    /// <summary>Reads a member's name and its colon.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public ReadOnlySpan<byte> ReadName()
    {
        int start = _position;
        ReadOnlySpan<byte> name = ReadRawName(out TextTraits traits);
        if ((traits & TextTraits.Escaped) != 0 && !TextDecoder.TryUnescape(name, out name))
            Fail(JsonError.InvalidText, start);
        _name = name;
        return name;
    }

    /// <summary>The name that was read last.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public readonly ReadOnlySpan<byte> Name => _name;

    /// <summary>Reads a member's name and its colon as text, for a dictionary's key.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public string ReadKey()
    {
        int start = _position;
        ReadOnlySpan<byte> raw = ReadRawName(out TextTraits traits);
        if (!TextDecoder.TryGetString(raw, traits, out string key))
            Fail(JsonError.InvalidText, start);
        return key;
    }

    /// <summary>Reads a member's name and its colon as an integer, as <see cref="ReadSigned"/> does.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public long ReadSignedKey(long maximum)
    {
        int start = _position;
        ReadOnlySpan<byte> name = ReadName();
        if (Utf8Parser.TryParse(name, out long key, out int length) && length == name.Length && key <= maximum && key >= -maximum - 1)
            return key;
        Fail(JsonError.InvalidValue, start);
        return 0;
    }

    /// <summary>Reads a member's name and its colon as an integer, as <see cref="ReadUnsigned"/> does.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public ulong ReadUnsignedKey(ulong maximum)
    {
        int start = _position;
        ReadOnlySpan<byte> name = ReadName();
        if (Utf8Parser.TryParse(name, out ulong key, out int length) && length == name.Length && key <= maximum)
            return key;
        Fail(JsonError.InvalidValue, start);
        return 0;
    }

    /// <summary>Reads null if it stands here.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public bool TryReadNull()
    {
        if (Peek() != 'n')
            return false;
        ReadWord("null"u8);
        return true;
    }

    /// <summary>Reads true or false.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public bool ReadBoolean()
    {
        if (Peek() != 't')
        {
            ReadWord("false"u8);
            return false;
        }

        ReadWord("true"u8);
        return !Failed;
    }

    /// <summary>Reads an integer from -<paramref name="maximum"/> - 1 to <paramref name="maximum"/>.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public long ReadSigned(long maximum)
    {
        bool negative = Peek() == '-';
        int start = _position;
        ulong magnitude = ReadDigits(negative ? 1 : 0);
        if (magnitude > (ulong)maximum + (negative ? 1UL : 0UL))
        {
            Fail(JsonError.NumberOutOfRange, start);
            return 0;
        }

        return negative ? unchecked(-(long)magnitude) : (long)magnitude;
    }

    /// <summary>Reads an integer from 0 to <paramref name="maximum"/>.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public ulong ReadUnsigned(ulong maximum)
    {
        Peek();
        int start = _position;
        ulong value = ReadDigits(0);
        if (value <= maximum)
            return value;
        Fail(JsonError.NumberOutOfRange, start);
        return 0;
    }

    /// <summary>Reads a number of double precision.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public double ReadDouble()
    {
        ReadOnlySpan<byte> number = ReadNumber(out int start);
        if (ShortNumber.TryRead(number, out ShortNumber plain) && plain.TryGetDouble(out double exact))
            return exact;
        if (Utf8Parser.TryParse(number, out double value, out int length) && length == number.Length)
            return value;
        Fail(JsonError.NumberOutOfRange, start);
        return 0;
    }

    /// <summary>Reads a number of single precision.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public float ReadSingle()
    {
        ReadOnlySpan<byte> number = ReadNumber(out int start);
        if (Utf8Parser.TryParse(number, out float value, out int length) && length == number.Length)
            return value;
        Fail(JsonError.NumberOutOfRange, start);
        return 0;
    }

    /// <summary>Reads a decimal number.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public decimal ReadDecimal()
    {
        ReadOnlySpan<byte> number = ReadNumber(out int start);
        if (ShortNumber.TryRead(number, out ShortNumber plain))
            return plain.ToDecimal();
        if (Utf8Parser.TryParse(number, out decimal value, out int length, Exponent(number)) && length == number.Length)
            return value;
        Fail(JsonError.NumberOutOfRange, start);
        return 0;
    }

    /// <summary>Reads a string. Null is not one: ask <see cref="TryReadNull"/> first.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public string ReadString()
    {
        ReadOnlySpan<byte> raw = ReadRawString(out TextTraits traits);
        _valueStart = _position - raw.Length - 2;
        if (!TextDecoder.TryGetString(raw, traits, out string text))
            Fail(JsonError.InvalidText, _valueStart);
        return text;
    }

    /// <summary>Passes over a value of any kind.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public void Skip()
    {
        int next = Peek();
        if (next is '{' or '[')
        {
            int end = ValueWalker.FindEnd(_json, _position, MaxDepth - _depth);
            if (end != ValueWalker.NotFound)
            {
                _position = end;
                return;
            }
        }
        else if (next == '"')
        {
            ReadRawString(out _);
            return;
        }
        else if (next > '"')
        {
            int length = ValueWalker.MeasureShort(_json, _position);
            _position += length;
            if (length != 0)
                return;
        }

        SkipByTokens();
    }

    /// <summary>Reads the next member's name and its colon, from a value's end. False at the object's end.</summary>
    /// <remarks>Members whose names the filter does not let pass are passed over.</remarks>
    [EditorBrowsable(EditorBrowsableState.Never)]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool NextName(ulong filter)
    {
        // Small objects end here.
        int position = _position;
        if ((uint)position < (uint)_json.Length && _json[position] == '}')
        {
            _position = position + 1;
            _depth--;
            return false;
        }

        return FindNextName(filter);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private bool FindNextName(ulong filter)
    {
        if (!TryReadNextName(_position))
        {
            if (!NextMember())
                return false;
            ReadName();
        }

        return NameFilter.MayHold(filter, _name) || SkipToName(filter);
    }

    /// <summary>Passes over a member's value and reads the next member's name and its colon. False at the object's end.</summary>
    /// <remarks>Members whose names the filter does not let pass are passed over too.</remarks>
    [EditorBrowsable(EditorBrowsableState.Never)]
    [MethodImpl(MethodImplOptions.NoInlining)]
    public bool SkipToName(ulong filter)
    {
        if (ValueWalker.CanFindNames && _isWalkable)
            return Jump(filter);
        if (MemberRow.IsSupported)
            return SkipInRow(filter);

        // A short value and the name after it are passed in one step.
        do
        {
            if (!TryStep())
            {
                Skip();
                if (!NextMember())
                    return false;
                ReadName();
            }

            if (NameFilter.MayHold(filter, _name))
                return true;
        }
        while (true);
    }

    // The row passes over what is usual, and the reader over one value or name that is not. Then the row goes on.
    private bool SkipInRow(ulong filter)
    {
        bool isAfterValue = false;
        while (true)
        {
            int position = _position;
            bool isFound = MemberRow.TryFindName(_json, ref position, ref isAfterValue, filter, out int start, out int length);
            bool isMoved = position != _position;
            _position = position;
            if (isFound)
            {
                _name = MemoryMarshal.CreateReadOnlySpan(ref Unsafe.Add(ref MemoryMarshal.GetReference(_json), start), length);
                return true;
            }

            if (!isAfterValue)
            {
                Skip();

                // Often the member after an object is a wanted one, and for a single name the row takes longer to start.
                isAfterValue = !TryReadNextName(_position);
                if (!isAfterValue && NameFilter.MayHold(filter, _name))
                    return true;
            }
            else if (!isMoved)
            {
                if (!NextMember())
                    return false;
                ReadName();
                if (NameFilter.MayHold(filter, _name))
                    return true;
                isAfterValue = false;
            }
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private bool TryStep()
    {
        int end = MemberWalker.FindValueEnd(_json, _position);
        return end != MemberWalker.NotFound && TryReadNextName(end);
    }

    // The usual forms only. Otherwise nothing is read.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private bool TryReadNextName(int end)
    {
        ReadOnlySpan<byte> json = _json;
        int quote = MemberWalker.FindNameEnd(json, end, out int start);
        if (quote == MemberWalker.NotFound)
            return false;

        _position = quote + 2;
        _name = MemoryMarshal.CreateReadOnlySpan(ref Unsafe.Add(ref MemoryMarshal.GetReference(json), start), quote - start);
        return true;
    }

    private bool Jump(ulong filter)
    {
        int found = ValueWalker.FindName(_json, _position, MaxDepth - _depth + 1, filter, out int length);
        if (found == ValueWalker.NotFound)
        {
            // What it does not like comes before the next wanted member, so no later jump would get past it either.
            _isWalkable = false;
            return SkipToName(filter);
        }

        if (found > ValueWalker.NotFound)
        {
            _position = found;
            _depth--;
            return false;
        }

        _position = ~found;
        ReadOnlySpan<byte> rest = _json[(_position + 1)..];
        if ((uint)length < (uint)rest.Length - 1 && rest[length + 1] == ':')
        {
            _position += length + 3;
            _name = rest[..length];
        }
        else
        {
            ReadName();
        }

        return true;
    }

    // Finds the error and its place, or the end of a value that is neither an object nor an array.
    internal void SkipByTokens()
    {
        // One bit for each level: whether it is an object.
        ulong objects = 0;
        int levels = 0;
        do
        {
            int next = Peek();
            bool entered = false;
            if (next is '{' or '[')
            {
                bool isObject = next == '{';
                entered = isObject ? StartObject() : StartArray();
                if (entered)
                {
                    objects = (objects << 1) | (isObject ? 1UL : 0UL);
                    levels++;
                    if (isObject)
                        ReadRawName(out _);
                }
            }
            else
            {
                SkipScalar(next);
            }

            while (!entered && levels > 0)
            {
                bool isObject = (objects & 1) != 0;
                entered = isObject ? NextMember() : NextElement();
                if (!entered)
                {
                    objects >>= 1;
                    levels--;
                }
                else if (isObject)
                {
                    ReadRawName(out _);
                }
            }
        }
        while (levels > 0);
    }

    /// <summary>Stops at an object that lacks required members.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public void FailMissing(params ReadOnlySpan<string?> names)
    {
        if (Failed)
            return;
        string missing = "";
        foreach (string? name in names)
        {
            if (name is not null)
                missing = string.Concat(missing, missing.Length == 0 ? "" : ", ", name);
        }

        Fail(JsonError.MissingMember, new JsonFault(string.Concat("The object lacks required members: ", missing, ".")), _position);
    }

    /// <summary>Stops at a member that its type does not know.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public void FailUnknown() => Fail(JsonError.UnknownMember);

    /// <summary>Stops at an object that says it is of a type that is not listed.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public void FailKind(scoped ReadOnlySpan<byte> kind)
    {
        Peek();
        Fail(JsonError.InvalidDerivedType, new JsonFault(string.Concat("The object is of a type that is not in the list of derived types: ", TextDecoder.GetValidString(kind), ".")), _position);
    }

    /// <summary>Stops at an object that doesn't say which type it is, unless it has another error.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public void FailNoKind()
    {
        Peek();
        int start = _position;
        Skip();
        Fail(JsonError.InvalidDerivedType, new JsonFault("The object doesn't say which derived type it is, and the type itself is abstract."), start);
    }

    /// <summary>Reads a string or null.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public string? ReadStringOrNull() => TryReadNull() ? null : ReadString();

    /// <summary>Checks that the document ends here, and throws the first error if there was one.</summary>
    internal void End()
    {
        ExpectEnd();
        ThrowIfFailed();
    }

    // The same without an exception.
    internal void ExpectEnd()
    {
        if (Peek() >= 0)
            Fail(JsonError.DataAfterValue);
    }

    // The same for a value that begins somewhere in a longer document.
    internal void EndInside(JsonOrigin origin)
    {
        ExpectEnd();
        if (Failed)
            JsonErrors.ThrowInside(origin, _json, _error, _errorPosition, _fault);
    }

    /// <summary>Throws the first error if there was one.</summary>
    internal readonly void ThrowIfFailed()
    {
        if (!Failed)
            return;
        _large?.Throw(_error, _errorPosition, _fault);
        JsonErrors.Throw(_json, _error, _errorPosition, _fault);
    }

    // The bytes that a string stands for, not checked to be UTF-8. For the types that are written as strings.
    internal ReadOnlySpan<byte> ReadText()
    {
        ReadOnlySpan<byte> raw = ReadRawText(out bool isEscaped);
        if (isEscaped && !TextDecoder.TryUnescape(raw, out raw))
            FailValue();
        return raw;
    }

    // The same as it stands in the document.
    internal ReadOnlySpan<byte> ReadRawText(out bool isEscaped)
    {
        ReadOnlySpan<byte> raw = ReadRawString(out TextTraits traits);
        _valueStart = _position - raw.Length - 2;
        isEscaped = (traits & TextTraits.Escaped) != 0;
        return raw;
    }

    // The same for a member's name and its colon.
    internal ReadOnlySpan<byte> ReadKeyText()
    {
        _valueStart = _position;
        return ReadName();
    }

    // Where a value of any kind stands, without the white space around it. It is passed over.
    internal Range ReadRange()
    {
        Peek();
        int start = _position;
        Skip();
        return start.._position;
    }

    // The value as it stands in the document. Empty after an error.
    internal ReadOnlySpan<byte> ReadRaw()
    {
        Range range = ReadRange();
        return Failed ? default : _json[range];
    }

    internal void FailSecondKind() => Fail(JsonError.InvalidDerivedType, new JsonFault("The object says twice which type it is."), _position);

    // A name was not UTF-8. Its value comes next.
    internal void FailName() => Fail(JsonError.InvalidText);

    internal bool IsAt(byte next) => Peek() == next;

    // The reader says of a name that is wrong that it is where the white space before it begins. After an opening brace it has
    // already passed that, but a piece of an object has its brace in the place of a comma.
    internal void MoveErrorInFirstName(int nameStart)
    {
        if (_error is JsonError.InvalidText or JsonError.InvalidValue && _errorPosition == nameStart)
            _errorPosition = 1;
    }

    // Whether no further object or array can be opened.
    internal readonly bool IsDeepest => _depth == MaxDepth;

    internal bool IsAtString() => Peek() == '"';

    // The string just read is not one of its type's.
    internal void FailValue() => Fail(JsonError.InvalidValue, _valueStart);

    // The next byte that is not white space, or -1 at the end. Mostly there is no space, so one comparison is enough.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private int Peek()
    {
        ReadOnlySpan<byte> json = _json;
        int position = _position;
        return (uint)position < (uint)json.Length && json[position] > ' ' ? json[position] : PeekPastSpace();
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private int PeekPastSpace()
    {
        _hasSpace = true;
        return WhiteSpace.Skip(_json, ref _position);
    }

    // Apart, because each generated type and each list would hold a copy of it otherwise.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private bool Open(byte open, byte close)
    {
        if (Peek() != open)
        {
            FailHere();
            return false;
        }

        if (_depth == MaxDepth)
        {
            Fail(JsonError.TooDeep);
            return false;
        }

        _position++;
        if (Peek() == close)
        {
            _position++;
            return false;
        }

        _depth++;
        return true;
    }

    private bool Next(byte close)
    {
        int next = Peek();
        if (next == ',')
        {
            _position++;
            return true;
        }

        if (next == close)
        {
            _position++;
            _depth--;
            return false;
        }

        FailHere();
        return false;
    }

    private ReadOnlySpan<byte> ReadRawName(out TextTraits traits)
    {
        ReadOnlySpan<byte> name = ReadRawString(out traits);
        if (Peek() == ':')
        {
            _position++;
            return name;
        }

        FailHere();
        traits = TextTraits.None;
        return default;
    }

    // The bytes between a string's quotes.
    private ReadOnlySpan<byte> ReadRawString(out TextTraits traits)
    {
        traits = TextTraits.None;
        if (Peek() != '"')
        {
            FailHere();
            return default;
        }

        int start = _position + 1;
        int end = StringScanner.FindEnd(_json, start, out traits, out JsonError error);
        if (error != JsonError.None)
        {
            Fail(error, end);
            traits = TextTraits.None;
            return default;
        }

        _position = end + 1;
        return _json[start..end];
    }

    private ulong ReadDigits(int sign)
    {
        int start = Math.Min(_position + sign, _json.Length);
        int count = IntegerParser.Read(_json[start..], out ulong magnitude, out JsonError error);
        if (count != 0)
        {
            _position = start + count;
            return magnitude;
        }

        if (start == _json.Length || error == JsonError.NumberOutOfRange)
            Fail(start == _json.Length ? JsonError.UnexpectedEnd : error);
        else
            FailHere(JsonError.InvalidNumber);
        return 0;
    }

    private ReadOnlySpan<byte> ReadNumber(out int start)
    {
        Peek();
        start = _position;
        ReadOnlySpan<byte> rest = _json[start..];
        int length = NumberScanner.Measure(rest);
        if (length == 0)
        {
            FailHere(JsonError.InvalidNumber);
            return default;
        }

        _position = start + length;
        return rest[..length];
    }

    private static char Exponent(ReadOnlySpan<byte> number) => number.IndexOfAny((byte)'e', (byte)'E') < 0 ? '\0' : 'e';

    private void SkipScalar(int next)
    {
        switch (next)
        {
            case '"': ReadRawString(out _); break;
            case 't': ReadWord("true"u8); break;
            case 'f': ReadWord("false"u8); break;
            case 'n': ReadWord("null"u8); break;
            default: ReadNumber(out _); break;
        }
    }

    private void ReadWord(ReadOnlySpan<byte> word)
    {
        ReadOnlySpan<byte> rest = _json[_position..];
        if (rest.StartsWith(word))
        {
            _position += word.Length;
            return;
        }

        Fail(word.StartsWith(rest) ? JsonError.UnexpectedEnd : JsonError.UnexpectedByte);
    }

    private void FailHere(JsonError otherwise = JsonError.UnexpectedByte) =>
        Fail(_position == _json.Length ? JsonError.UnexpectedEnd : otherwise);

    private void Fail(JsonError error) => Fail(error, _position);

    private void Fail(JsonError error, JsonFault fault, int position)
    {
        if (!Failed)
            _fault = fault;
        Fail(error, position);
    }

    // Going to the end makes every further call stop at once.
    private void Fail(JsonError error, int position)
    {
        if (_error == JsonError.None)
        {
            _error = error;
            _errorPosition = position;
        }

        _position = _json.Length;
    }
}
