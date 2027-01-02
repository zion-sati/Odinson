using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;

namespace Odinson.Writing;

// Copies the characters that a string may hold as they are, sixteen or thirty-two at a time where there are as many.
internal static class SafeText
{
    // Each half of a byte names the groups it can be in, and an unsafe byte is in one that both name: the control characters and
    // all from 128 on, " & ' +, < >, \, ` and 127.
    private const byte Row = 1, Row2 = 2, Row3 = 4, Row5 = 8, Row6 = 16, Row7 = 32;

    private static Vector128<byte> LowGroups => Vector128.Create(
        Row | Row6, Row, Row | Row2, Row, Row, Row, Row | Row2, Row | Row2,
        Row, Row, Row, Row | Row2, Row | Row3 | Row5, Row, Row | Row3, Row | Row7);

    private static Vector128<byte> HighGroups =>
        Vector128.Create(Row, Row, Row2, Row3, 0, Row5, Row6, Row7, Row, Row, Row, Row, Row, Row, Row, Row);

    // Up to the first character that needs an escape or no longer fits. The result is their number.
    public static int Copy(ReadOnlySpan<char> text, Span<byte> destination)
    {
        int length = Math.Min(text.Length, destination.Length);
        ref ushort source = ref Unsafe.As<char, ushort>(ref MemoryMarshal.GetReference(text));
        ref byte target = ref MemoryMarshal.GetReference(destination);
        if (Avx2.IsSupported && length >= Vector256<byte>.Count)
            return CopyLonger(ref source, ref target, length);
        if (length >= Vector128<byte>.Count)
            return CopyLong(ref source, ref target, length);
        if (length >= Vector128<ushort>.Count)
            return CopyEights(ref source, ref target, length);
        if (length >= Vector64<ushort>.Count)
            return CopyFours(ref source, ref target, length);

        if (length == 0 || !CharacterEscaper.IsSafe(text[0]))
            return 0;
        target = (byte)source;
        if (length == 1 || !CharacterEscaper.IsSafe(text[1]))
            return 1;
        Unsafe.Add(ref target, 1) = (byte)Unsafe.Add(ref source, 1);
        if (length == 2 || !CharacterEscaper.IsSafe(text[2]))
            return 2;
        Unsafe.Add(ref target, 2) = (byte)Unsafe.Add(ref source, 2);
        return 3;
    }

    // Eight to fifteen characters: the first eight and the last eight, which may overlap.
    private static int CopyEights(ref ushort source, ref byte target, int length)
    {
        int second = length - Vector128<ushort>.Count;
        Vector128<byte> bytes = Narrow(Vector128.LoadUnsafe(ref source), Vector128.LoadUnsafe(ref source, (nuint)second));
        bytes.GetLower().StoreUnsafe(ref target);
        bytes.GetUpper().StoreUnsafe(ref target, (nuint)second);
        Vector128<byte> found = FindUnsafe(bytes);
        return found == Vector128<byte>.Zero ? length : CountSafe(found, Vector128<ushort>.Count, second);
    }

    // Four to seven characters in the same way.
    private static int CopyFours(ref ushort source, ref byte target, int length)
    {
        int second = length - Vector64<ushort>.Count;
        var characters = Vector128.Create(Vector64.LoadUnsafe(ref source), Vector64.LoadUnsafe(ref source, (nuint)second));
        Vector128<byte> bytes = Narrow(characters, characters);
        Unsafe.WriteUnaligned(ref target, bytes.AsUInt32().GetElement(0));
        Unsafe.WriteUnaligned(ref Unsafe.Add(ref target, second), bytes.AsUInt32().GetElement(1));
        Vector128<byte> found = FindUnsafe(bytes);
        return found == Vector128<byte>.Zero ? length : CountSafe(found, Vector64<ushort>.Count, second);
    }

    // How many characters come before the first unsafe one, if there are two halves and the other one starts at second.
    private static int CountSafe(Vector128<byte> found, int half, int second)
    {
        int first = FirstOf(found);
        return first < half ? first : second + first - half;
    }

    // The last sixteen may overlap those before.
    private static int CopyLong(ref ushort source, ref byte target, int length)
    {
        int last = length - Vector128<byte>.Count;
        int i = 0;
        while (true)
        {
            Vector128<byte> bytes = Narrow(
                Vector128.LoadUnsafe(ref source, (nuint)i), Vector128.LoadUnsafe(ref source, (nuint)(i + Vector128<ushort>.Count)));
            bytes.StoreUnsafe(ref target, (nuint)i);
            Vector128<byte> found = FindUnsafe(bytes);
            if (found != Vector128<byte>.Zero)
                return i + FirstOf(found);
            if (i == last)
                return length;
            i = Math.Min(i + Vector128<byte>.Count, last);
        }
    }

    // The same with 32.
    private static int CopyLonger(ref ushort source, ref byte target, int length)
    {
        int last = length - Vector256<byte>.Count;
        int i = 0;
        while (true)
        {
            Vector256<byte> bytes = Narrow(
                Vector256.LoadUnsafe(ref source, (nuint)i), Vector256.LoadUnsafe(ref source, (nuint)(i + Vector256<ushort>.Count)));
            bytes.StoreUnsafe(ref target, (nuint)i);
            Vector256<byte> found = FindUnsafe(bytes);
            if (found != Vector256<byte>.Zero)
                return i + BitOperations.TrailingZeroCount(~Vector256.Equals(found, Vector256<byte>.Zero).ExtractMostSignificantBits());
            if (i == last)
                return length;
            i = Math.Min(i + Vector256<byte>.Count, last);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector256<byte> Narrow(Vector256<ushort> first, Vector256<ushort> second)
    {
        Vector256<ushort> most = Vector256.Create((ushort)byte.MaxValue);
        Vector256<byte> halves = Avx2.PackUnsignedSaturate(Vector256.Min(first, most).AsInt16(), Vector256.Min(second, most).AsInt16());
        return Avx2.Permute4x64(halves.AsUInt64(), 0b11_01_10_00).AsByte();
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector256<byte> FindUnsafe(Vector256<byte> characters)
    {
        Vector256<byte> half = Vector256.Create((byte)15);
        return Avx2.Shuffle(Vector256.Create(LowGroups, LowGroups), characters & half) &
            Avx2.Shuffle(Vector256.Create(HighGroups, HighGroups), (characters.AsUInt16() >> 4).AsByte() & half);
    }

    // A character over 255 becomes 255.
    private static Vector128<byte> Narrow(Vector128<ushort> first, Vector128<ushort> second)
    {
        Vector128<ushort> most = Vector128.Create((ushort)byte.MaxValue);
        return Vector128.Narrow(Vector128.Min(first, most), Vector128.Min(second, most));
    }

    // CharacterEscaper.IsSafe for sixteen characters: not zero for each that is not. A character over 255 has become 255, which
    // is not safe either.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector128<byte> FindUnsafe(Vector128<byte> characters)
    {
        Vector128<byte> half = Vector128.Create((byte)15);
        return Vector128.ShuffleNative(LowGroups, characters & half) &
            Vector128.ShuffleNative(HighGroups, (characters.AsUInt16() >> 4).AsByte() & half);
    }

    // Apart, because it takes many instructions on some processors and is rarely needed.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int FirstOf(Vector128<byte> found) =>
        BitOperations.TrailingZeroCount(Vector128.GreaterThan(found, Vector128<byte>.Zero).ExtractMostSignificantBits());
}
