using System;
using System.Buffers.Binary;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;

namespace Odinson.Reading;

// Passes over white space between values: one space after a colon, or a line's end and the next line's indentation.
internal static class WhiteSpace
{
    private const ulong EightSpaces = 0x2020202020202020;

    // A bit for each of the four bytes that are white space.
    private const ulong Characters = (1UL << ' ') | (1UL << '\n') | (1UL << '\r') | (1UL << '\t');

    // Moves position to the first byte that is not white space. The result is that byte, or -1 at the end.
    public static int Skip(ReadOnlySpan<byte> json, ref int position)
    {
        int next = position;
        while ((uint)next < (uint)json.Length)
        {
            byte character = json[next];
            if (character > ' ' || ((1UL << character) & Characters) == 0)
            {
                position = next;
                return character;
            }

            next++;
            if (character == '\n')
                next = SkipSpaces(json, next);
        }

        position = next;
        return -1;
    }

    // The index after the spaces that stand here. A few of them may be left where the document ends soon.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int SkipSpaces(ReadOnlySpan<byte> json, int position)
    {
        if (Avx2.IsSupported)
        {
            // Nearly every indentation is shorter.
            for (; json.Length - position >= Vector256<byte>.Count; position += Vector256<byte>.Count)
            {
                uint others = ~Vector256.Equals(Vector256.LoadUnsafe(ref MemoryMarshal.GetReference(json), (nuint)position), Vector256.Create((byte)' ')).ExtractMostSignificantBits();
                if (others != 0)
                    return position + CountBelow(others);
            }
        }

        if (Sse2.IsSupported)
        {
            for (; json.Length - position >= Vector128<byte>.Count; position += Vector128<byte>.Count)
            {
                uint spaces = Vector128.Equals(Vector128.LoadUnsafe(ref MemoryMarshal.GetReference(json), (nuint)position), Vector128.Create((byte)' ')).ExtractMostSignificantBits();
                if (spaces != ushort.MaxValue)
                    return position + CountBelow(~spaces);
            }

            return position;
        }

        // A processor guesses how many words it takes, and waits only for the last one.
        for (; json.Length - position >= sizeof(ulong); position += sizeof(ulong))
        {
            ulong others = BinaryPrimitives.ReadUInt64LittleEndian(json[position..]) ^ EightSpaces;
            if (others == 0)
                continue;
            if ((uint)others == 0)
            {
                position += sizeof(uint);
                others >>= 32;
            }

            return (byte)others != 0 ? position : position + (BitOperations.TrailingZeroCount(others) >> 3);
        }

        return position;
    }

    // The place of the lowest bit. Made with branches, which a processor guesses, as most indentations are a multiple of four:
    // then it goes on reading there before the mask is ready.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int CountBelow(uint bits)
    {
        int count = 0;
        if ((ushort)bits == 0)
        {
            count = 16;
            bits >>= 16;
        }

        if ((byte)bits == 0)
        {
            count += 8;
            bits >>= 8;
        }

        if ((bits & 15) == 0)
        {
            count += 4;
            bits >>= 4;
        }

        return (bits & 1) != 0 ? count : count + BitOperations.TrailingZeroCount(bits);
    }
}
