using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Odinson.Reading;

// Compares bytes whatever the case of their letters. The wanted ones are ASCII.
internal static class AnyCase
{
    private const ulong Each = 0x0101010101010101;
    private const ulong CaseBit = 0x20 * Each;

    public static bool StartsWith(ReadOnlySpan<byte> json, ReadOnlySpan<byte> name) =>
        json.Length >= name.Length && Matches(ref MemoryMarshal.GetReference(json), ref MemoryMarshal.GetReference(name), name.Length);

    public static bool Equals(ReadOnlySpan<byte> bytes, ReadOnlySpan<byte> name) => bytes.Length == name.Length && StartsWith(bytes, name);

    private static bool Matches(ref byte bytes, ref byte name, int length)
    {
        if (length < sizeof(ulong))
            return Matches(ReadShort(ref bytes, length), ReadShort(ref name, length));

        // The last eight may overlap with those before.
        int last = length - sizeof(ulong);
        for (int i = 0; i < last; i += sizeof(ulong))
        {
            if (!Matches(Read<ulong>(ref bytes, i), Read<ulong>(ref name, i)))
                return false;
        }

        return Matches(Read<ulong>(ref bytes, last), Read<ulong>(ref name, last));
    }

    // Eight bytes at once. Upper and lower case differ in one bit, and so only that bit may differ, and only where the name has
    // a letter.
    private static bool Matches(ulong bytes, ulong name) => ((bytes ^ name) & ~CaseBits(name)) == 0;

    // The bit in each byte that is a letter. The sums stay within their bytes, as all are ASCII.
    private static ulong CaseBits(ulong name)
    {
        ulong lower = name | CaseBit;
        return (lower + (0x80 - 'a') * Each & ~(lower + (0x7F - 'z') * Each) & 0x80 * Each) >> 2;
    }

    // Up to seven bytes, some of them twice.
    private static ulong ReadShort(ref byte bytes, int length)
    {
        if (length >= sizeof(uint))
            return Read<uint>(ref bytes, 0) | (ulong)Read<uint>(ref bytes, length - sizeof(uint)) << 32;
        return length == 0 ? 0 : bytes | (ulong)Unsafe.Add(ref bytes, length / 2) << 8 | (ulong)Unsafe.Add(ref bytes, length - 1) << 16;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static T Read<T>(ref byte bytes, int start) => Unsafe.ReadUnaligned<T>(ref Unsafe.Add(ref bytes, start));
}
