using System;
using System.Buffers.Binary;

namespace Odinson.Formats;

// Mixes a name into 64 bits. The generator places an enum's names by it, and the reader finds them again. So it must never
// change: a program has the places that were worked out when it was built.
internal static class NameHash
{
    private const ulong Factor = 0x9E3779B97F4A7C15;

    // The first and the last bytes, which overlap in a short name, and the length. Names that differ only in between get the
    // same number, and are then compared one after the other.
    public static ulong Mix(ReadOnlySpan<byte> name)
    {
        int length = name.Length;
        ulong first, last;
        if (length >= sizeof(ulong))
        {
            first = BinaryPrimitives.ReadUInt64LittleEndian(name);
            last = BinaryPrimitives.ReadUInt64LittleEndian(name.Slice(length - sizeof(ulong)));
        }
        else if (length >= sizeof(uint))
        {
            first = BinaryPrimitives.ReadUInt32LittleEndian(name);
            last = BinaryPrimitives.ReadUInt32LittleEndian(name.Slice(length - sizeof(uint)));
        }
        else if (length > 0)
        {
            first = name[0];
            last = (ulong)name[length >> 1] << 8 | name[length - 1];
        }
        else
        {
            return 0;
        }

        ulong mixed = unchecked((last * Factor ^ first) + (ulong)length);
        return mixed ^ mixed >> 32;
    }

    // One of 2 to the power of 64 - shift places.
    public static int PlaceOf(ReadOnlySpan<byte> name, ulong multiplier, int shift) => PlaceOf(Mix(name), multiplier, shift);

    // The same for the value of a name.
    public static int PlaceOf(ulong value, ulong multiplier, int shift) => (int)(unchecked(value * multiplier) >> shift);
}
