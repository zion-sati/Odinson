using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.Arm;
using System.Runtime.Intrinsics.X86;

namespace Odinson.Reading;

// What 64 bytes of a document are: one bit for each byte, the first one in the lowest.
internal readonly struct ByteBlock
{
    public const int Length = 64;

    // With AVX2 all separators and brackets, the brackets with other bytes, and the colons and opening brackets with other bytes.
    // Otherwise the commas, colons, opening and closing brackets.
    private readonly ulong _first, _second, _third, _fourth;

    private ByteBlock(ulong quotes, ulong backslashes, ulong controls, ulong spaces, ulong first, ulong second, ulong third, ulong fourth)
    {
        Quotes = quotes;
        Backslashes = backslashes;
        Controls = controls;
        Spaces = spaces;
        _first = first;
        _second = second;
        _third = third;
        _fourth = fourth;
    }

    public ulong Quotes { get; }

    public ulong Backslashes { get; }

    // All bytes below the space.
    public ulong Controls { get; }

    // Tabs and line ends too.
    public ulong Spaces { get; }

    // Commas and colons, braces and brackets, where outside has a bit.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void FindTokens(ulong outside, out ulong separators, out ulong commas, out ulong colons, out ulong brackets, out ulong opens, out ulong closes)
    {
        if (Avx2.IsSupported)
        {
            // Two control characters look like a comma and a colon to the table.
            ulong all = _first & outside & ~Controls;
            brackets = all & _second;
            separators = all & ~_second;
            commas = separators & ~_third;
            colons = separators & _third;
            opens = brackets & _third;
            closes = brackets & ~_third;
            return;
        }

        commas = _first & outside;
        colons = _second & outside;
        opens = _third & outside;
        closes = _fourth & outside;
        separators = commas | colons;
        brackets = opens | closes;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ByteBlock Read(ref byte source)
    {
        if (Avx2.IsSupported)
            return ReadByTwo(Vector256.LoadUnsafe(ref source), Vector256.LoadUnsafe(ref source, 32));
        Vector128<byte> a = Vector128.LoadUnsafe(ref source), b = Vector128.LoadUnsafe(ref source, 16), c = Vector128.LoadUnsafe(ref source, 32), d = Vector128.LoadUnsafe(ref source, 48);
        return AdvSimd.Arm64.IsSupported ? ReadByBits(a, b, c, d) : ReadByFour(a, b, c, d);
    }

    // Fewer than 64 bytes, with spaces after them.
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static ByteBlock ReadLast(ReadOnlySpan<byte> rest)
    {
        Span<byte> bytes = stackalloc byte[Length];
        bytes.Fill((byte)' ');
        rest.CopyTo(bytes);
        return Read(ref MemoryMarshal.GetReference(bytes));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ByteBlock ReadByTwo(Vector256<byte> a, Vector256<byte> b)
    {
        Vector256<byte> quote = Vector256.Create((byte)'"'), backslash = Vector256.Create((byte)'\\'), last = Vector256.Create((byte)31);

        // Bit 5 set makes each bracket the brace above it.
        Vector256<byte> spaces = Vector256.Create(Vector128.Create((byte)' ', 0, 0, 0, 0, 0, 0, 0, 0, (byte)'\t', (byte)'\n', 0, 0, (byte)'\r', 0, 0));
        // By the low half of the byte. Both are no token where the table has 0, which has no bit 5.
        Vector256<byte> tokens = Vector256.Create(Vector128.Create(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, (byte)':', (byte)'{', (byte)',', (byte)'}', 0, 0));
        Vector256<byte> bit = Vector256.Create((byte)32);
        return new ByteBlock(
            Join(Vector256.Equals(a, quote), Vector256.Equals(b, quote)),
            Join(Vector256.Equals(a, backslash), Vector256.Equals(b, backslash)),
            Join(Vector256.Equals(Vector256.Min(a, last), a), Vector256.Equals(Vector256.Min(b, last), b)),
            Join(Vector256.Equals(Avx2.Shuffle(spaces, a), a), Vector256.Equals(Avx2.Shuffle(spaces, b), b)),
            Join(Vector256.Equals(Avx2.Shuffle(tokens, a), a | bit), Vector256.Equals(Avx2.Shuffle(tokens, b), b | bit)),
            Join(a + a, b + b), // Bit 6, which brackets have and separators do not.
            Join(Vector256.ShiftLeft(a.AsUInt16(), 6).AsByte(), Vector256.ShiftLeft(b.AsUInt16(), 6).AsByte()), // Bit 1.
            0);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ulong Join(Vector256<byte> a, Vector256<byte> b) => a.ExtractMostSignificantBits() | (ulong)b.ExtractMostSignificantBits() << 32;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ByteBlock ReadByFour(Vector128<byte> a, Vector128<byte> b, Vector128<byte> c, Vector128<byte> d)
    {
        Vector128<byte> quote = Vector128.Create((byte)'"'), backslash = Vector128.Create((byte)'\\'), space = Vector128.Create((byte)' ');
        Vector128<byte> wa = Kind(a), wb = Kind(b), wc = Kind(c), wd = Kind(d);
        Vector128<byte> comma = Vector128.Create((byte)1), colon = Vector128.Create((byte)2), open = Vector128.Create((byte)4), close = Vector128.Create((byte)8), white = Vector128.Create((byte)48);
        return new ByteBlock(
            Join(Vector128.Equals(a, quote), Vector128.Equals(b, quote), Vector128.Equals(c, quote), Vector128.Equals(d, quote)),
            Join(Vector128.Equals(a, backslash), Vector128.Equals(b, backslash), Vector128.Equals(c, backslash), Vector128.Equals(d, backslash)),
            Join(Vector128.LessThan(a, space), Vector128.LessThan(b, space), Vector128.LessThan(c, space), Vector128.LessThan(d, space)),
            Join(Has(wa, white), Has(wb, white), Has(wc, white), Has(wd, white)),
            Join(Has(wa, comma), Has(wb, comma), Has(wc, comma), Has(wd, comma)),
            Join(Has(wa, colon), Has(wb, colon), Has(wc, colon), Has(wd, colon)),
            Join(Has(wa, open), Has(wb, open), Has(wc, open), Has(wd, open)),
            Join(Has(wa, close), Has(wb, close), Has(wc, close), Has(wd, close)));
    }

    // ARM64 has no instruction that takes a bit from each byte. Here every byte becomes eight answers, one in each bit, and
    // these are transposed: first each fourth byte goes into a vector of its own, then bits move between the four vectors.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ByteBlock ReadByBits(Vector128<byte> a, Vector128<byte> b, Vector128<byte> c, Vector128<byte> d)
    {
        Vector128<byte> even = AdvSimd.Arm64.UnzipEven(a, b), odd = AdvSimd.Arm64.UnzipOdd(a, b);
        Vector128<byte> evenAfter = AdvSimd.Arm64.UnzipEven(c, d), oddAfter = AdvSimd.Arm64.UnzipOdd(c, d);
        a = AdvSimd.Arm64.UnzipEven(even, evenAfter);
        b = AdvSimd.Arm64.UnzipEven(odd, oddAfter);
        c = AdvSimd.Arm64.UnzipOdd(even, evenAfter);
        d = AdvSimd.Arm64.UnzipOdd(odd, oddAfter);

        Vector128<byte> quote = Vector128.Create((byte)'"');
        Vector128<byte> quotes = AdvSimd.ShiftRightAndInsert(
            AdvSimd.ShiftRightAndInsert(Vector128.Equals(d, quote), Vector128.Equals(c, quote), 1),
            AdvSimd.ShiftRightAndInsert(Vector128.Equals(b, quote), Vector128.Equals(a, quote), 1), 2);
        quotes = AdvSimd.ShiftRightAndInsert(quotes, quotes, 4);

        a = Kind(a);
        b = Kind(b);
        c = Kind(c);
        d = Kind(d);
        Vector128<byte> ones = Vector128.Create((byte)0x55), twos = Vector128.Create((byte)0x33);
        Vector128<byte> ab0 = Vector128.ConditionalSelect(ones, a, b << 1), ab1 = Vector128.ConditionalSelect(ones, a >>> 1, b);
        Vector128<byte> cd0 = Vector128.ConditionalSelect(ones, c, d << 1), cd1 = Vector128.ConditionalSelect(ones, c >>> 1, d);

        // Each half byte is now one answer for four bytes in a row: the groups 1 and 16, 2 and 32, 4 and 64, 8 and 128.
        Vector128<byte> first = Vector128.ConditionalSelect(twos, ab0, cd0 << 2), second = Vector128.ConditionalSelect(twos, ab1, cd1 << 2);
        Vector128<byte> third = Vector128.ConditionalSelect(twos, ab0 >>> 2, cd0), fourth = Vector128.ConditionalSelect(twos, ab1 >>> 2, cd1);
        even = AdvSimd.Arm64.UnzipEven(first, second);
        odd = AdvSimd.Arm64.UnzipOdd(first, second);
        evenAfter = AdvSimd.Arm64.UnzipEven(third, fourth);
        oddAfter = AdvSimd.Arm64.UnzipOdd(third, fourth);
        Vector128<ulong> separators = AdvSimd.ShiftLeftAndInsert(even, odd, 4).AsUInt64(), spaces = AdvSimd.ShiftRightAndInsert(odd, even, 4).AsUInt64();
        Vector128<ulong> brackets = AdvSimd.ShiftLeftAndInsert(evenAfter, oddAfter, 4).AsUInt64(), others = AdvSimd.ShiftRightAndInsert(oddAfter, evenAfter, 4).AsUInt64();
        return new ByteBlock(
            AdvSimd.ShiftRightLogicalNarrowingLower(quotes.AsUInt16(), 4).AsUInt64().ToScalar(),
            others.ToScalar(), others.GetElement(1), (spaces | Vector128.Shuffle(spaces, Vector128.Create(1UL, 0))).ToScalar(),
            separators.ToScalar(), separators.GetElement(1), brackets.ToScalar(), brackets.GetElement(1));
    }

    // Each half of a byte names groups: 1 the comma, 2 the colon, 4 and 8 what opens and closes, 16 the space,
    // 32 the tab and line ends, 64 the backslash, 128 all control characters.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector128<byte> Kind(Vector128<byte> bytes)
    {
        Vector128<byte> low = Vector128.Create((byte)144, 128, 128, 128, 128, 128, 128, 128, 128, 160, 162, 132, 193, 168, 128, 128);
        Vector128<byte> high = Vector128.Create((byte)160, 128, 17, 2, 0, 76, 0, 12, 0, 0, 0, 0, 0, 0, 0, 0);
        // Only ARM64 shifts single bytes.
        Vector128<byte> highHalf = AdvSimd.IsSupported ? AdvSimd.ShiftRightLogical(bytes, 4) : (bytes.AsUInt16() >> 4).AsByte() & Vector128.Create((byte)15);
        return Vector128.ShuffleNative(low, bytes & Vector128.Create((byte)15)) & Vector128.ShuffleNative(high, highHalf);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector128<byte> Has(Vector128<byte> kinds, Vector128<byte> kind) => ~Vector128.Equals(kinds & kind, Vector128<byte>.Zero);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ulong Join(Vector128<byte> a, Vector128<byte> b, Vector128<byte> c, Vector128<byte> d) =>
        a.ExtractMostSignificantBits() | (ulong)b.ExtractMostSignificantBits() << 16 | (ulong)c.ExtractMostSignificantBits() << 32 | (ulong)d.ExtractMostSignificantBits() << 48;
}
