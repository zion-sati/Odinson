using System.Buffers.Binary;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;

namespace Odinson.Reading;

// Finds where a string ends. Escapes are checked on the way, so that decoding them later needs no checks of their form.
internal static class StringScanner
{
    private const ulong EveryByte = 0x0101010101010101;
    private const ulong HighBits = 0x80 * EveryByte;

    // start is the first byte after the opening quote. The result is the closing quote's index, or where the error stands.
    public static int FindEnd(ReadOnlySpan<byte> json, int start, out TextTraits traits, out JsonError error)
    {
        traits = TextTraits.None;
        error = JsonError.None;
        int position = FindStop(json, start, ref traits);
        return (uint)position < (uint)json.Length && json[position] == '"' ? position : FindEndAfter(json, position, ref traits, out error);
    }

    // The same from a stop that is not a quote. Most strings have none, so this stays out of the way.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int FindEndAfter(ReadOnlySpan<byte> json, int position, ref TextTraits traits, out JsonError error)
    {
        error = JsonError.None;
        while (true)
        {
            if (position == json.Length)
            {
                error = JsonError.UnexpectedEnd;
                return position;
            }

            if (json[position] == '"')
                return position;

            if (json[position] != '\\')
            {
                error = JsonError.ControlCharacterInString;
                return position;
            }

            int length = EscapeReader.Read(json[position..], out _);
            if (length == 0)
            {
                error = JsonError.InvalidEscape;
                return position;
            }

            traits |= TextTraits.Escaped;
            position = FindStop(json, position + length, ref traits);
        }
    }

    // The next quote, backslash or control character, or the end. x86 finds the place in a vector with one instruction. ARM64
    // needs several and a slow move to another register, so words are faster there: most strings are short. A tiny document
    // never enters the loop over vectors.
    private static int FindStop(ReadOnlySpan<byte> json, int position, ref TextTraits traits)
    {
        if (Avx2.IsSupported && json.Length - position >= Vector256<byte>.Count)
            return FindStopByLongVectors(json, position, ref traits);
        return Sse2.IsSupported && json.Length - position >= Vector128<byte>.Count
            ? FindStopByVectors(json, position, isNonAscii: false, ref traits)
            : FindStopByWords(json, position, isNonAscii: false, ref traits);
    }

    private static int FindStopByLongVectors(ReadOnlySpan<byte> json, int position, ref TextTraits traits)
    {
        ref byte first = ref MemoryMarshal.GetReference(json);
        Vector256<byte> all = default;
        do
        {
            Vector256<byte> bytes = Vector256.LoadUnsafe(ref first, (nuint)position);
            uint stops = (Vector256.Equals(bytes, Vector256.Create((byte)'"')) | Vector256.Equals(bytes, Vector256.Create((byte)'\\')) |
                Vector256.Equals(Vector256.Min(bytes, Vector256.Create((byte)31)), bytes)).ExtractMostSignificantBits();
            if (stops != 0)
            {
                int before = BitOperations.TrailingZeroCount(stops);
                uint high = all.ExtractMostSignificantBits() | (bytes.ExtractMostSignificantBits() & ((1U << before) - 1));
                return Finish(position + before, high != 0, ref traits);
            }

            all |= bytes;
            position += Vector256<byte>.Count;
        }
        while (json.Length - position >= Vector256<byte>.Count);

        bool isNonAscii = all.ExtractMostSignificantBits() != 0;
        return json.Length - position >= Vector128<byte>.Count
            ? FindStopByVectors(json, position, isNonAscii, ref traits)
            : FindStopByWords(json, position, isNonAscii, ref traits);
    }

    private static int FindStopByVectors(ReadOnlySpan<byte> json, int position, bool isNonAscii, ref TextTraits traits)
    {
        ref byte first = ref MemoryMarshal.GetReference(json);
        Vector128<byte> all = default;
        do
        {
            Vector128<byte> bytes = Vector128.LoadUnsafe(ref first, (nuint)position);
            uint stops = (Vector128.Equals(bytes, Vector128.Create((byte)'"')) | Vector128.Equals(bytes, Vector128.Create((byte)'\\')) |
                Vector128.LessThan(bytes, Vector128.Create((byte)' '))).ExtractMostSignificantBits();
            if (stops != 0)
            {
                int before = BitOperations.TrailingZeroCount(stops);
                uint high = all.ExtractMostSignificantBits() | (bytes.ExtractMostSignificantBits() & ((1U << before) - 1));
                return Finish(position + before, isNonAscii || high != 0, ref traits);
            }

            all |= bytes;
            position += Vector128<byte>.Count;
        }
        while (json.Length - position >= Vector128<byte>.Count);

        return FindStopByWords(json, position, isNonAscii || all.ExtractMostSignificantBits() != 0, ref traits);
    }

    // Inlined, because a short string ends within its first word or two.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int FindStopByWords(ReadOnlySpan<byte> json, int position, bool isNonAscii, ref TextTraits traits)
    {
        ulong high = isNonAscii ? HighBits : 0;
        while (json.Length - position >= sizeof(ulong))
        {
            ulong bytes = BinaryPrimitives.ReadUInt64LittleEndian(json[position..]);
            ulong quote = bytes ^ ('"' * EveryByte);
            ulong backslash = bytes ^ ('\\' * EveryByte);

            // The high bit of each byte that is one of the three. A borrow can only add bits above the first true one.
            ulong stops = (((quote - EveryByte) & ~quote) | ((backslash - EveryByte) & ~backslash) |
                ((bytes - (' ' * EveryByte)) & ~bytes)) & HighBits;
            if (stops != 0)
            {
                int before = BitOperations.TrailingZeroCount(stops) & ~7;
                high |= bytes & ((1UL << before) - 1);
                return Finish(position + (before >> 3), (high & HighBits) != 0, ref traits);
            }

            high |= bytes;
            position += sizeof(ulong);
        }

        while (position < json.Length && json[position] is not ((byte)'"' or (byte)'\\' or < (byte)' '))
            high |= json[position++];
        return Finish(position, (high & HighBits) != 0, ref traits);
    }

    private static int Finish(int position, bool isNonAscii, ref TextTraits traits)
    {
        if (isNonAscii)
            traits |= TextTraits.NonAscii;
        return position;
    }
}
