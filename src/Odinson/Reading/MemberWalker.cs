using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.Arm;

namespace Odinson.Reading;

// Goes from one member to the next as most documents have them: nothing between them, or one space after a colon and a line's
// end with spaces after a comma. Whatever is different it leaves to the reader.
internal static class MemberWalker
{
    public const int NotFound = 0;

    // The end of a string, a word or a short number that stands here or after one space.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int FindValueEnd(ReadOnlySpan<byte> json, int position)
    {
        if (json.Length - position <= Vector128<byte>.Count)
            return NotFound;
        if (At(json, position) == ' ')
            position++;
        if (At(json, position) == '"')
            return FindQuote(json, position + 1) is > NotFound and int quote ? quote + 1 : NotFound;
        return ValueWalker.MeasureShort(json, position) is > 0 and int length ? position + length : NotFound;
    }

    // position is a value's end. start becomes the first byte of the next member's name, and the result is its closing quote's
    // index, which a colon follows.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int FindNameEnd(ReadOnlySpan<byte> json, int position, out int start)
    {
        start = 0;
        if (json.Length - position <= Vector128<byte>.Count + 2 || At(json, position) != ',')
            return NotFound;
        position++;
        if (At(json, position) != '"')
        {
            // A space, or a line end and the next line's spaces.
            if (At(json, position) is not ((byte)' ' or (byte)'\n'))
                return NotFound;
            position = At(json, position) == '\n' ? WhiteSpace.SkipSpaces(json, position + 1) : position + 1;
            if (position >= json.Length || At(json, position) != '"')
                return NotFound;
        }

        start = position + 1;
        int quote = FindQuote(json, start);
        return quote != NotFound && quote + 1 < json.Length && At(json, quote + 1) == ':' ? quote : NotFound;
    }

    // The quote that ends a string without escapes.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int FindQuote(ReadOnlySpan<byte> json, int position)
    {
        if (AdvSimd.IsSupported && json.Length - position >= 2 * sizeof(ulong))
        {
            // Names are short, and a word's answer is where it is needed at once.
            ulong stops = FindStops(ReadWord(json, position));
            if (stops == 0)
                stops = FindStops(ReadWord(json, position += sizeof(ulong)));
            if (stops != 0)
            {
                position += BitOperations.TrailingZeroCount(stops) >> 3;
                return At(json, position) == '"' ? position : NotFound;
            }

            position += sizeof(ulong);
        }

        for (; json.Length - position >= Vector128<byte>.Count; position += Vector128<byte>.Count)
        {
            Vector128<byte> bytes = Read(json, position);
            int stop = FirstOf(Vector128.Equals(bytes, Vector128.Create((byte)'"')) | Vector128.Equals(bytes, Vector128.Create((byte)'\\')) |
                Vector128.LessThan(bytes, Vector128.Create((byte)' ')), Vector128<byte>.Count);
            if (stop != Vector128<byte>.Count)
                return At(json, position + stop) == '"' ? position + stop : NotFound;
        }

        return NotFound;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ulong FindStops(ulong bytes)
    {
        const ulong every = 0x0101010101010101;
        ulong quote = bytes ^ ('"' * every), backslash = bytes ^ ('\\' * every);
        return (((quote - every) & ~quote) | ((backslash - every) & ~backslash) | ((bytes - (' ' * every)) & ~bytes)) & (0x80 * every);
    }

    // The first byte with all bits set, or otherwise.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int FirstOf(Vector128<byte> bytes, int otherwise)
    {
        if (AdvSimd.IsSupported)
        {
            // Four bits for each byte.
            ulong halves = AdvSimd.ShiftRightLogicalNarrowingLower(bytes.AsUInt16(), 4).AsUInt64().ToScalar();
            return halves == 0 ? otherwise : BitOperations.TrailingZeroCount(halves) >> 2;
        }

        uint bits = bytes.ExtractMostSignificantBits();
        return bits == 0 ? otherwise : BitOperations.TrailingZeroCount(bits);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static byte At(ReadOnlySpan<byte> json, int position) => Unsafe.Add(ref MemoryMarshal.GetReference(json), position);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ulong ReadWord(ReadOnlySpan<byte> json, int position) => Unsafe.ReadUnaligned<ulong>(ref Unsafe.Add(ref MemoryMarshal.GetReference(json), position));

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector128<byte> Read(ReadOnlySpan<byte> json, int position) => Vector128.LoadUnsafe(ref MemoryMarshal.GetReference(json), (nuint)position);
}
