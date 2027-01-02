using System;
using System.Buffers.Binary;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.Arm;
using System.Runtime.Intrinsics.X86;

namespace Odinson.Reading;

// Finds the end of an object or array that nobody wants, or the next member that someone may want, and checks all before it, 64
// bytes at a time. Whatever it does not like it leaves to the reader, which knows the error and its place.
//
// Each byte of a block is one bit, and so is each rule about which token may follow which: all tokens of a block are checked
// at once. Only brackets are looked at one by one, for what they enclose, and numbers and words, for how they are written.
//
// What the loop calls for most blocks has to be inlined, and Native AOT has no profile that tells it so. A call takes the
// vectors out of their registers, which cost ARM64 a third of the time.
internal static class ValueWalker
{
    public const int NotFound = -1;

    // Looking for names in the same walk needs more registers than other processors have: there it is faster to go from member to
    // member.
    public static bool CanFindNames => AdvSimd.IsSupported;

    // start is where the object or array begins. The result is the index after its end, or NotFound.
    public static int FindEnd(ReadOnlySpan<byte> json, int start, int maxLevels) => Walk(json, start, 0, maxLevels, 0, out _);

    // start is where a member's value is expected. The result is the index after the end of the member's object, NotFound,
    // or the complement of the index where a name begins that the filter lets pass, and its length, or -1 where that is not known.
    public static int FindName(ReadOnlySpan<byte> json, int start, int maxLevels, ulong filter, out int length) =>
        Walk(json, start, 1, maxLevels, filter, out length);

    // levels is 1 inside of an object, whose names the filter is for, and otherwise 0.
    [SkipLocalsInit]
    private static int Walk(ReadOnlySpan<byte> json, int start, int levels, int maxLevels, ulong filter, out int nameLength)
    {
        nameLength = -1;
        ref byte first = ref Unsafe.Add(ref MemoryMarshal.GetReference(json), start);
        int length = json.Length - start;

        // One bit: the block begins with a byte that stands after a backslash, or inside a number or word.
        ulong isNextEscaped = 0, wasScalar = 0;

        // All bits: the block begins inside a string.
        ulong inString = 0;

        // One bit: the block's first token comes after one of these. What is read here stands where a value may.
        ulong isAfterSeparator = 1, isBeforeName = 0, isAfterName = 0;

        // One bit for each level: whether it is an object.
        ulong objects = (ulong)levels;
        for (int place = 0; place < length; place += ByteBlock.Length)
        {
            ByteBlock block = length - place >= ByteBlock.Length ? ByteBlock.Read(ref Unsafe.Add(ref first, place)) : ByteBlock.ReadLast(json[(start + place)..]);
            ulong escaped = TextMasks.FindEscaped(block.Backslashes, ref isNextEscaped);
            ulong quotes = block.Quotes & ~escaped;

            // From each opening quote up to before the closing one.
            ulong strings = TextMasks.Toggle(quotes) ^ inString;
            inString = (ulong)((long)strings >> 63);

            // Nothing but text, which changes nothing.
            if (strings == ulong.MaxValue && (quotes | escaped | block.Controls) == 0)
                continue;

            // A string and a number or word are tokens where they begin.
            block.FindTokens(~strings, out ulong separators, out ulong commas, out ulong colons, out ulong brackets, out ulong opens, out ulong closes);
            ulong texts = quotes & strings;
            ulong others = ~(block.Spaces | separators | brackets | quotes | strings);
            ulong scalars = others & ~(others << 1 | wasScalar);
            wasScalar = others >> 63;

            ulong begins = texts | scalars | opens;
            ulong tokens = begins | separators | closes;

            // After a comma or colon, and after a comma or opening bracket, where an object has its names. After a comma it is both.
            ulong afterSeparator = FindNext(separators, tokens, ref isAfterSeparator);
            ulong names = FindNext(commas | opens, tokens, ref isBeforeName);
            ulong afterName = FindNext(names & texts, tokens, ref isAfterName);

            // A value or name comes after one of these three, and nowhere else. Only a closing bracket may come there too, after an
            // opening one.
            ulong wrong = ((names | afterSeparator) ^ begins) & ~(closes & names & ~afterSeparator) | (block.Controls & strings);

            // What only an array may hold: no name where an object has one. And an object has its colons after names and nowhere else.
            ulong elements = (names & ~(texts | closes)) | (afterName ^ colons);
            ulong inside = ulong.MaxValue;
            ulong candidates = names & texts;
            int name = NotFound;
            for (; ; brackets &= brackets - 1)
            {
                // Up to the next bracket, and with it, all is in the same object or array.
                ulong part = brackets ^ (brackets - 1);
                if (((objects & 1) != 0 ? elements : colons) is var misplaced && (misplaced & part) != 0)
                    return NotFound;
                if (CanFindNames && filter != 0 && levels == 1)
                {
                    name = FindName(block, quotes, candidates & part, ref Unsafe.Add(ref first, place), filter);
                    if (name != NotFound)
                    {
                        inside = (1UL << name) - 1;
                        break;
                    }
                }

                if (brackets == 0)
                    break;
                elements &= ~part;
                colons &= ~part;
                candidates &= ~part;
                int bracket = BitOperations.TrailingZeroCount(brackets);
                ulong isObject = (uint)Unsafe.Add(ref first, place + bracket) >> 5 & 1;
                if ((opens >> bracket & 1) != 0)
                {
                    if (++levels > maxLevels)
                        return NotFound;
                    objects = objects << 1 | isObject;
                    continue;
                }

                if (isObject != (objects & 1))
                    return NotFound;
                objects >>= 1;
                if (--levels == 0)
                {
                    inside = part;
                    break;
                }
            }

            if ((wrong & inside) != 0)
                return NotFound;
            for (scalars &= inside; scalars != 0; scalars &= scalars - 1)
            {
                if (!IsScalar(json, start + place + BitOperations.TrailingZeroCount(scalars)))
                    return NotFound;
            }

            escaped &= strings & inside;
            if (escaped != 0 && !AreEscapes(json, start + place, escaped))
                return NotFound;
            if (name != NotFound)
            {
                // The name's end, if it is in this block and nothing before it needs a look.
                ulong behind = quotes >> name >> 1;
                if (behind != 0 && ((block.Backslashes | block.Controls) >> name >> 1 & ((behind & (0 - behind)) - 1)) == 0)
                    nameLength = BitOperations.TrailingZeroCount(behind);
                return ~(start + place + name);
            }

            if (levels == 0)
                return start + place + ByteBlock.Length - BitOperations.LeadingZeroCount(inside);
        }

        return NotFound;
    }

    // The first of some names in a block that the filter lets pass. One that holds a backslash or goes on in the next block passes too.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int FindName(ByteBlock block, ulong quotes, ulong names, ref byte bytes, ulong filter)
    {
        for (; names != 0; names &= names - 1)
        {
            int start = BitOperations.TrailingZeroCount(names);
            ulong behind = quotes >> start >> 1;
            int length = BitOperations.TrailingZeroCount(behind);
            if (behind == 0 || (block.Backslashes >> start >> 1 & ((behind & (0 - behind)) - 1)) != 0 || NameFilter.MayHold(filter, length, Unsafe.Add(ref bytes, start + 1)))
                return start;
        }

        return NotFound;
    }

    // The tokens that come next after some of them. Where one of these is added to itself, a bit is carried over the gap behind it
    // to the next token. isNext is the bit that is carried to the next block.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ulong FindNext(ulong some, ulong tokens, ref ulong isNext)
    {
        ulong carriers = some | ~tokens;
        ulong sum = carriers + some + isNext;
        isNext = (some | (carriers & ~sum)) >> 63;
        return sum & tokens;
    }

    private static bool AreEscapes(ReadOnlySpan<byte> json, int place, ulong escaped)
    {
        for (; escaped != 0; escaped &= escaped - 1)
        {
            int position = place + BitOperations.TrailingZeroCount(escaped);
            if (EscapeReader.Read(json[(position - 1)..], out _) == 0)
                return false;
        }

        return true;
    }

    // The length of a word or of up to seven digits, if a value may end after it. Otherwise 0, which means nothing yet.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int MeasureShort(ReadOnlySpan<byte> json, int position)
    {
        if (json.Length - position <= sizeof(ulong))
            return 0;
        ulong characters = Unsafe.ReadUnaligned<ulong>(ref Unsafe.Add(ref MemoryMarshal.GetReference(json), position));
        if (!BitConverter.IsLittleEndian)
            characters = BinaryPrimitives.ReverseEndianness(characters);
        int length = (uint)characters switch
        {
            0x65757274 => 4, // true
            0x6C6C756E => 4, // null
            0x736C6166 => (byte)(characters >> 32) == 'e' ? 5 : 0, // false
            _ => IntegerParser.CountDigits(characters),
        };
        return length is > 0 and < sizeof(ulong) && IsEnd((byte)(characters >> 8 * length)) && (length == 1 || (byte)characters != '0') ? length : 0;
    }

    // A number, true, false or null that ends where a value may end.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool IsScalar(ReadOnlySpan<byte> json, int position) => MeasureShort(json, position) != 0 || IsAnyScalar(json, position);

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool IsAnyScalar(ReadOnlySpan<byte> json, int position)
    {
        ReadOnlySpan<byte> rest = json[position..];
        int length = rest[0] switch
        {
            (byte)'t' => rest.StartsWith("true"u8) ? 4 : 0,
            (byte)'f' => rest.StartsWith("false"u8) ? 5 : 0,
            (byte)'n' => rest.StartsWith("null"u8) ? 4 : 0,
            _ => NumberScanner.Measure(rest),
        };
        return length != 0 && length < rest.Length && IsEnd(rest[length]);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool IsEnd(byte next) => next is (byte)',' or (byte)'}' or (byte)']' or (byte)' ' or (byte)'\n' or (byte)'\r' or (byte)'\t';
}
