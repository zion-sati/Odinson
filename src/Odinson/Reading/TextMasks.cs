using System.Runtime.CompilerServices;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;

namespace Odinson.Reading;

// What is text and what is not, in blocks of 64 bytes with one bit for each.
internal static class TextMasks
{
    private const ulong OddBits = 0xAAAAAAAAAAAAAAAA;

    // The characters that a backslash stands before. A row of backslashes escapes every second one.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ulong FindEscaped(ulong backslashes, ref ulong isNextEscaped)
    {
        if (backslashes == 0)
        {
            ulong before = isNextEscaped;
            isNextEscaped = 0;
            return before;
        }

        ulong starts = backslashes & ~isNextEscaped;
        ulong codes = ((starts << 1 | OddBits) - starts) ^ OddBits;
        ulong escaped = codes ^ (backslashes | isNextEscaped);
        isNextEscaped = (codes & backslashes) >> 63;
        return escaped;
    }

    // Each bit becomes the parity of all bits up to it.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ulong Toggle(ulong bits)
    {
        if (Pclmulqdq.IsSupported)
            return Pclmulqdq.CarrylessMultiply(Vector128.CreateScalar(bits), Vector128<ulong>.AllBitsSet, 0).ToScalar();
        bits ^= bits << 1;
        bits ^= bits << 2;
        bits ^= bits << 4;
        bits ^= bits << 8;
        bits ^= bits << 16;
        return bits ^ bits << 32;
    }
}
