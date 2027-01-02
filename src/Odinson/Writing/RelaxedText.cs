using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.Arm;
using System.Runtime.Intrinsics.X86;

namespace Odinson.Writing;

// Writes the characters that RelaxedEscaper leaves as they are in UTF-8, and the escapes of two characters. They go 16 at a time
// in any mix, so that it makes no difference how often a text goes from one kind to another. There are four ways: for
// ASCII only, for the letters of East Asia only, for both of them, which needs fewer steps, and for all others. What none
// of them knows goes one at a time.
internal static class RelaxedText
{
    // How many characters go at a time.
    public const int Count = 16;

    private const int Spare = 32;

    // Whether characters that all take three bytes get a way of their own. Where this is false, the size counts more.
    private static bool HasWideStep => Avx2.IsSupported || AdvSimd.Arm64.IsSupported;

    // For four characters, of which each has four bytes: which of these it takes. The place in the table is a number with the base 3:
    // how many bytes each takes after its first one, the first character as the lowest digit.
    private static ReadOnlySpan<byte> Packings =>
    [
        0, 4, 8, 12, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3,
        0, 1, 4, 8, 12, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3,
        0, 1, 2, 4, 8, 12, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3,
        0, 4, 5, 8, 12, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3,
        0, 1, 4, 5, 8, 12, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3,
        0, 1, 2, 4, 5, 8, 12, 3, 3, 3, 3, 3, 3, 3, 3, 3,
        0, 4, 5, 6, 8, 12, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3,
        0, 1, 4, 5, 6, 8, 12, 3, 3, 3, 3, 3, 3, 3, 3, 3,
        0, 1, 2, 4, 5, 6, 8, 12, 3, 3, 3, 3, 3, 3, 3, 3,
        0, 4, 8, 9, 12, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3,
        0, 1, 4, 8, 9, 12, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3,
        0, 1, 2, 4, 8, 9, 12, 3, 3, 3, 3, 3, 3, 3, 3, 3,
        0, 4, 5, 8, 9, 12, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3,
        0, 1, 4, 5, 8, 9, 12, 3, 3, 3, 3, 3, 3, 3, 3, 3,
        0, 1, 2, 4, 5, 8, 9, 12, 3, 3, 3, 3, 3, 3, 3, 3,
        0, 4, 5, 6, 8, 9, 12, 3, 3, 3, 3, 3, 3, 3, 3, 3,
        0, 1, 4, 5, 6, 8, 9, 12, 3, 3, 3, 3, 3, 3, 3, 3,
        0, 1, 2, 4, 5, 6, 8, 9, 12, 3, 3, 3, 3, 3, 3, 3,
        0, 4, 8, 9, 10, 12, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3,
        0, 1, 4, 8, 9, 10, 12, 3, 3, 3, 3, 3, 3, 3, 3, 3,
        0, 1, 2, 4, 8, 9, 10, 12, 3, 3, 3, 3, 3, 3, 3, 3,
        0, 4, 5, 8, 9, 10, 12, 3, 3, 3, 3, 3, 3, 3, 3, 3,
        0, 1, 4, 5, 8, 9, 10, 12, 3, 3, 3, 3, 3, 3, 3, 3,
        0, 1, 2, 4, 5, 8, 9, 10, 12, 3, 3, 3, 3, 3, 3, 3,
        0, 4, 5, 6, 8, 9, 10, 12, 3, 3, 3, 3, 3, 3, 3, 3,
        0, 1, 4, 5, 6, 8, 9, 10, 12, 3, 3, 3, 3, 3, 3, 3,
        0, 1, 2, 4, 5, 6, 8, 9, 10, 12, 3, 3, 3, 3, 3, 3,
        0, 4, 8, 12, 13, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3,
        0, 1, 4, 8, 12, 13, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3,
        0, 1, 2, 4, 8, 12, 13, 3, 3, 3, 3, 3, 3, 3, 3, 3,
        0, 4, 5, 8, 12, 13, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3,
        0, 1, 4, 5, 8, 12, 13, 3, 3, 3, 3, 3, 3, 3, 3, 3,
        0, 1, 2, 4, 5, 8, 12, 13, 3, 3, 3, 3, 3, 3, 3, 3,
        0, 4, 5, 6, 8, 12, 13, 3, 3, 3, 3, 3, 3, 3, 3, 3,
        0, 1, 4, 5, 6, 8, 12, 13, 3, 3, 3, 3, 3, 3, 3, 3,
        0, 1, 2, 4, 5, 6, 8, 12, 13, 3, 3, 3, 3, 3, 3, 3,
        0, 4, 8, 9, 12, 13, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3,
        0, 1, 4, 8, 9, 12, 13, 3, 3, 3, 3, 3, 3, 3, 3, 3,
        0, 1, 2, 4, 8, 9, 12, 13, 3, 3, 3, 3, 3, 3, 3, 3,
        0, 4, 5, 8, 9, 12, 13, 3, 3, 3, 3, 3, 3, 3, 3, 3,
        0, 1, 4, 5, 8, 9, 12, 13, 3, 3, 3, 3, 3, 3, 3, 3,
        0, 1, 2, 4, 5, 8, 9, 12, 13, 3, 3, 3, 3, 3, 3, 3,
        0, 4, 5, 6, 8, 9, 12, 13, 3, 3, 3, 3, 3, 3, 3, 3,
        0, 1, 4, 5, 6, 8, 9, 12, 13, 3, 3, 3, 3, 3, 3, 3,
        0, 1, 2, 4, 5, 6, 8, 9, 12, 13, 3, 3, 3, 3, 3, 3,
        0, 4, 8, 9, 10, 12, 13, 3, 3, 3, 3, 3, 3, 3, 3, 3,
        0, 1, 4, 8, 9, 10, 12, 13, 3, 3, 3, 3, 3, 3, 3, 3,
        0, 1, 2, 4, 8, 9, 10, 12, 13, 3, 3, 3, 3, 3, 3, 3,
        0, 4, 5, 8, 9, 10, 12, 13, 3, 3, 3, 3, 3, 3, 3, 3,
        0, 1, 4, 5, 8, 9, 10, 12, 13, 3, 3, 3, 3, 3, 3, 3,
        0, 1, 2, 4, 5, 8, 9, 10, 12, 13, 3, 3, 3, 3, 3, 3,
        0, 4, 5, 6, 8, 9, 10, 12, 13, 3, 3, 3, 3, 3, 3, 3,
        0, 1, 4, 5, 6, 8, 9, 10, 12, 13, 3, 3, 3, 3, 3, 3,
        0, 1, 2, 4, 5, 6, 8, 9, 10, 12, 13, 3, 3, 3, 3, 3,
        0, 4, 8, 12, 13, 14, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3,
        0, 1, 4, 8, 12, 13, 14, 3, 3, 3, 3, 3, 3, 3, 3, 3,
        0, 1, 2, 4, 8, 12, 13, 14, 3, 3, 3, 3, 3, 3, 3, 3,
        0, 4, 5, 8, 12, 13, 14, 3, 3, 3, 3, 3, 3, 3, 3, 3,
        0, 1, 4, 5, 8, 12, 13, 14, 3, 3, 3, 3, 3, 3, 3, 3,
        0, 1, 2, 4, 5, 8, 12, 13, 14, 3, 3, 3, 3, 3, 3, 3,
        0, 4, 5, 6, 8, 12, 13, 14, 3, 3, 3, 3, 3, 3, 3, 3,
        0, 1, 4, 5, 6, 8, 12, 13, 14, 3, 3, 3, 3, 3, 3, 3,
        0, 1, 2, 4, 5, 6, 8, 12, 13, 14, 3, 3, 3, 3, 3, 3,
        0, 4, 8, 9, 12, 13, 14, 3, 3, 3, 3, 3, 3, 3, 3, 3,
        0, 1, 4, 8, 9, 12, 13, 14, 3, 3, 3, 3, 3, 3, 3, 3,
        0, 1, 2, 4, 8, 9, 12, 13, 14, 3, 3, 3, 3, 3, 3, 3,
        0, 4, 5, 8, 9, 12, 13, 14, 3, 3, 3, 3, 3, 3, 3, 3,
        0, 1, 4, 5, 8, 9, 12, 13, 14, 3, 3, 3, 3, 3, 3, 3,
        0, 1, 2, 4, 5, 8, 9, 12, 13, 14, 3, 3, 3, 3, 3, 3,
        0, 4, 5, 6, 8, 9, 12, 13, 14, 3, 3, 3, 3, 3, 3, 3,
        0, 1, 4, 5, 6, 8, 9, 12, 13, 14, 3, 3, 3, 3, 3, 3,
        0, 1, 2, 4, 5, 6, 8, 9, 12, 13, 14, 3, 3, 3, 3, 3,
        0, 4, 8, 9, 10, 12, 13, 14, 3, 3, 3, 3, 3, 3, 3, 3,
        0, 1, 4, 8, 9, 10, 12, 13, 14, 3, 3, 3, 3, 3, 3, 3,
        0, 1, 2, 4, 8, 9, 10, 12, 13, 14, 3, 3, 3, 3, 3, 3,
        0, 4, 5, 8, 9, 10, 12, 13, 14, 3, 3, 3, 3, 3, 3, 3,
        0, 1, 4, 5, 8, 9, 10, 12, 13, 14, 3, 3, 3, 3, 3, 3,
        0, 1, 2, 4, 5, 8, 9, 10, 12, 13, 14, 3, 3, 3, 3, 3,
        0, 4, 5, 6, 8, 9, 10, 12, 13, 14, 3, 3, 3, 3, 3, 3,
        0, 1, 4, 5, 6, 8, 9, 10, 12, 13, 14, 3, 3, 3, 3, 3,
        0, 1, 2, 4, 5, 6, 8, 9, 10, 12, 13, 14, 3, 3, 3, 3,
    ];

    // And how many bytes that is.
    private static ReadOnlySpan<byte> Lengths =>
    [
        4, 5, 6, 5, 6, 7, 6, 7, 8, 5, 6, 7, 6, 7, 8, 7, 8, 9, 6, 7, 8, 7, 8, 9, 8, 9, 10,
        5, 6, 7, 6, 7, 8, 7, 8, 9, 6, 7, 8, 7, 8, 9, 8, 9, 10, 7, 8, 9, 8, 9, 10, 9, 10, 11,
        6, 7, 8, 7, 8, 9, 8, 9, 10, 7, 8, 9, 8, 9, 10, 9, 10, 11, 8, 9, 10, 9, 10, 11, 10, 11, 12,
    ];

    // The most that Copy writes, which may be more than it says.
    public static int RoomFor(int length) => length * 3 + Spare;

    // Up to the first character that needs an escape of six bytes. The result is the number of characters. The destination has
    // RoomFor them.
    public static int Copy(ReadOnlySpan<char> text, ref byte destination, out int written)
    {
        ref ushort source = ref Unsafe.As<char, ushort>(ref MemoryMarshal.GetReference(text));
        ref byte target = ref destination;
        int read = 0;
        while (read < text.Length)
        {
            int left = text.Length - read;
            (Vector128<ushort> first, Vector128<ushort> second) = left >= Count
                ? (Vector128.LoadUnsafe(ref source, (nuint)read), Vector128.LoadUnsafe(ref source, (nuint)read + Count / 2))
                : LoadLast(ref Unsafe.Add(ref source, read), left, read);
            (Vector128<byte> low, Vector128<byte> high) = Split(first, second);
            Vector128<byte> ascii = ArePlainAscii(low, high);
            int count = CountFirst(ascii);
            if (count > 0 && (count == Count || read + count == text.Length))
            {
                low.StoreUnsafe(ref target);
                read += count;
                target = ref Unsafe.Add(ref target, count);
                continue;
            }

            Vector128<byte> eastAsian = ArePlainEastAsian(low, high);
            if (HasWideStep && CountFirst(eastAsian) == Count)
            {
                target = ref WriteEastAsian(low, high, ref target);
                read += Count;
                continue;
            }

            if (CountFirst(ascii | eastAsian) == Count)
            {
                target = ref WriteEastAsian(low, high, eastAsian, ref target);
                read += Count;
                continue;
            }

            target = ref WriteMixed(low, high, ascii, eastAsian, ref target, out count);
            read += count;
            if (count == Count)
                continue;
            if (read == text.Length || !TryWriteOne(text[read], ref target, out int length))
                break;
            read++;
            target = ref Unsafe.Add(ref target, length);
        }

        written = (int)Unsafe.ByteOffset(ref destination, ref target);
        return read;
    }

    // The lower and the upper bytes.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static (Vector128<byte> Low, Vector128<byte> High) Split(Vector128<ushort> first, Vector128<ushort> second)
    {
        if (AdvSimd.Arm64.IsSupported)
            return (AdvSimd.Arm64.UnzipEven(first.AsByte(), second.AsByte()), AdvSimd.Arm64.UnzipOdd(first.AsByte(), second.AsByte()));
        return (Vector128.Narrow(first, second), Vector128.Narrow(first >> 8, second >> 8));
    }

    // Fewer than 16, followed by zeros. There are as many as said before them.
    private static (Vector128<ushort> First, Vector128<ushort> Second) LoadLast(ref ushort source, int count, int before)
    {
        const int Half = Count / 2;
        if (count >= Half)
            return (Vector128.LoadUnsafe(ref source), LoadEnd(ref Unsafe.Add(ref source, count - Half), count - Half));
        if (count + before >= Half)
            return (LoadEnd(ref Unsafe.Add(ref source, count - Half), count), default);

        ulong first = 0, second = 0;
        for (int i = count - 1; i >= 4; i--)
            second = second << 16 | Unsafe.Add(ref source, i);
        for (int i = Math.Min(count, 4) - 1; i >= 0; i--)
            first = first << 16 | Unsafe.Add(ref source, i);
        return (Vector128.Create(first, second).AsUInt16(), default);
    }

    // The last of eight characters, followed by zeros.
    private static Vector128<ushort> LoadEnd(ref ushort source, int count)
    {
        Vector128<byte> places = Vector128<byte>.Indices + Vector128.Create((byte)(Count - count * 2));
        return Vector128.Shuffle(Vector128.LoadUnsafe(ref source).AsByte(), places).AsUInt16();
    }

    // Writes a character that stays as it is or has an escape of two bytes.
    private static bool TryWriteOne(char character, ref byte target, out int length)
    {
        if (!RelaxedEscaper.IsPlain(character))
        {
            byte letter = RelaxedEscaper.Letter(character);
            target = (byte)'\\';
            Unsafe.Add(ref target, 1) = letter;
            length = 2;
            return letter != 0;
        }

        if (character < 0x80)
        {
            target = (byte)character;
            length = 1;
        }
        else if (character < 0x800)
        {
            target = (byte)(0xC0 | character >> 6);
            Unsafe.Add(ref target, 1) = (byte)(0x80 | character & 0x3F);
            length = 2;
        }
        else
        {
            target = (byte)(0xE0 | character >> 12);
            Unsafe.Add(ref target, 1) = (byte)(0x80 | character >> 6 & 0x3F);
            Unsafe.Add(ref target, 2) = (byte)(0x80 | character & 0x3F);
            length = 3;
        }

        return true;
    }

    // How many of the first are set.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int CountFirst(Vector128<byte> found)
    {
        if (AdvSimd.IsSupported)
            return BitOperations.TrailingZeroCount(~AdvSimd.ShiftRightLogicalNarrowingLower(found.AsUInt16(), 4).AsUInt64().ToScalar()) >> 2;
        return BitOperations.TrailingZeroCount(~Vector128.ExtractMostSignificantBits(found));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector128<byte> ArePlainAscii(Vector128<byte> low, Vector128<byte> high) =>
        Vector128.Equals(high, default) & AreIn(low, 0x20, 0x7E) & ~(Are(low, (byte)'"') | Are(low, (byte)'\\'));

    // Chinese characters, kana with their punctuation, Hangul, and the wide forms. A few more in the pages next to them are left
    // to RelaxedEscaper. They take three bytes.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector128<byte> ArePlainEastAsian(Vector128<byte> low, Vector128<byte> high)
    {
        Vector128<byte> kana = Are(high, 0x30) & ~(Are(low, 0x00) | Are(low, 0x40) | AreIn(low, 0x97, 0x98));
        Vector128<byte> forms = Are(high, 0xFF) & AreIn(low, 0x01, 0xBE);
        return AreIn(high, 0x34, 0xA3) | AreIn(high, 0xAC, 0xD6) | kana | forms;
    }

    // The punctuation of many languages, and signs such as stars and arrows. They take three bytes too.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector128<byte> ArePlainSigns(Vector128<byte> low, Vector128<byte> high) =>
        (Are(high, 0x20) & AreIn(low, 0x10, 0x27)) | AreIn(high, 0x25, 0x2A);

    // Latin letters with accents, and the letters of Greek, Cyrillic, Hebrew and Arabic: in each page those from one to another.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector128<byte> ArePlainOfTwo(Vector128<byte> low, Vector128<byte> high)
    {
        Vector128<byte> page = Vector128.Min(high, Vector128.Create((byte)15));
        Vector128<byte> first = Vector128.ShuffleNative(
            Vector128.Create(0xA1, 0, 0, 0xA3, 0, 0xD0, 0, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF), page);
        Vector128<byte> last = Vector128.ShuffleNative(
            Vector128.Create(0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xEA, 0xFF, 0, 0, 0, 0, 0, 0, 0, 0, 0), page);
        return Vector128.GreaterThanOrEqual(low, first) & Vector128.LessThanOrEqual(low, last);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector128<byte> Are(Vector128<byte> values, byte value) => Vector128.Equals(values, Vector128.Create(value));

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector128<byte> AreIn(Vector128<byte> values, byte first, byte last) =>
        Vector128.LessThanOrEqual(values - Vector128.Create(first), Vector128.Create((byte)(last - first)));

    // Writes 16 characters which all take three bytes, four of them in each store of 16 bytes.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ref byte WriteEastAsian(Vector128<byte> low, Vector128<byte> high, ref byte target)
    {
        Vector128<byte> mark = Vector128.Create((byte)0x80), six = Vector128.Create((byte)0x3F);
        Vector128<byte> packing = Vector128.Create((byte)0, 1, 2, 4, 5, 6, 8, 9, 10, 12, 13, 14, 3, 3, 3, 3);
        Vector128<byte> first = (high >> 4) | Vector128.Create((byte)0xE0);
        Vector128<byte> second = Vector128.ConditionalSelect(six, (high << 2) | (low >> 6), mark);
        Vector128<byte> third = Vector128.ConditionalSelect(six, low, mark);
        if (Avx2.IsSupported)
        {
            // The first two bytes of each character, and the third. Each half of a vector has eight characters.
            Vector256<short> firstTwoBytes = Avx2.ConvertToVector256Int16(first) | Avx2.ConvertToVector256Int16(second) << 8;
            Vector256<short> thirds = Avx2.ConvertToVector256Int16(third);
            Vector256<byte> bothPackings = Vector256.Create(packing, packing);
            Vector256<byte> even = Avx2.Shuffle(Avx2.UnpackLow(firstTwoBytes, thirds).AsByte(), bothPackings);
            Vector256<byte> odd = Avx2.Shuffle(Avx2.UnpackHigh(firstTwoBytes, thirds).AsByte(), bothPackings);
            even.GetLower().StoreUnsafe(ref target);
            odd.GetLower().StoreUnsafe(ref target, 12);
            even.GetUpper().StoreUnsafe(ref target, 24);
            odd.GetUpper().StoreUnsafe(ref target, 36);
            return ref Unsafe.Add(ref target, 3 * Count);
        }

        (Vector128<ushort> firstTwo, Vector128<ushort> lastTwo) = (ZipLow(first, second).AsUInt16(), ZipHigh(first, second).AsUInt16());
        (Vector128<ushort> firstThird, Vector128<ushort> lastThird) = (ZipLow(third, third).AsUInt16(), ZipHigh(third, third).AsUInt16());
        Vector128.ShuffleNative(ZipLow(firstTwo, firstThird), packing).StoreUnsafe(ref target);
        Vector128.ShuffleNative(ZipHigh(firstTwo, firstThird), packing).StoreUnsafe(ref target, 12);
        Vector128.ShuffleNative(ZipLow(lastTwo, lastThird), packing).StoreUnsafe(ref target, 24);
        Vector128.ShuffleNative(ZipHigh(lastTwo, lastThird), packing).StoreUnsafe(ref target, 36);
        return ref Unsafe.Add(ref target, 3 * Count);
    }

    // Writes 16 characters which are ASCII or take three bytes. The result is where the next one belongs.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ref byte WriteEastAsian(Vector128<byte> low, Vector128<byte> high, Vector128<byte> three, ref byte target)
    {
        Vector128<byte> mark = Vector128.Create((byte)0x80), six = Vector128.Create((byte)0x3F);
        return ref WriteSixteen(
            Vector128.ConditionalSelect(three, (high >> 4) | Vector128.Create((byte)0xE0), low),
            Vector128.ConditionalSelect(six, (high << 2) | (low >> 6), mark),
            Vector128.ConditionalSelect(six, low, mark),
            three & Vector128.Create((byte)2),
            ref target);
    }

    // Writes up to 16 characters in UTF-8 or as an escape of two characters. The result is where the next one belongs.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ref byte WriteMixed(
        Vector128<byte> low, Vector128<byte> high, Vector128<byte> ascii, Vector128<byte> eastAsian, ref byte target, out int count)
    {
        Vector128<byte> quotes = Are(low, (byte)'"') | Are(low, (byte)'\\');
        Vector128<byte> letters = Vector128.ShuffleNative(
            Vector128.Create(0, 0, 0, 0, 0, 0, 0, 0, (byte)'b', (byte)'t', (byte)'n', 0, (byte)'f', (byte)'r', 0, 0),
            Vector128.Min(low, Vector128.Create((byte)15)));
        letters = ((quotes & low) | letters) & Vector128.Equals(high, default);
        Vector128<byte> escapes = Vector128.GreaterThan(letters, default);
        Vector128<byte> three = eastAsian | ArePlainSigns(low, high);
        Vector128<byte> two = ArePlainOfTwo(low, high);

        // Each has none, one or two more bytes. Those behind the last one have none, which then do not count.
        Vector128<byte> more = (three & Vector128.Create((byte)2)) | ((two | escapes) & Vector128.Create((byte)1));
        count = CountFirst(ascii | escapes | three | two);
        int surplus = Count - count;
        if (surplus != 0)
            more &= Vector128.LessThan(Vector128<byte>.Indices, Vector128.Create((byte)count));

        Vector128<byte> mark = Vector128.Create((byte)0x80), six = Vector128.Create((byte)0x3F);
        Vector128<byte> lastBits = Vector128.ConditionalSelect(six, low, mark);
        Vector128<byte> upperBits = (high << 2) | (low >> 6);
        Vector128<byte> first = Vector128.ConditionalSelect(two, upperBits | Vector128.Create((byte)0xC0), low);
        first = Vector128.ConditionalSelect(escapes, Vector128.Create((byte)'\\'), first);
        first = Vector128.ConditionalSelect(three, (high >> 4) | Vector128.Create((byte)0xE0), first);
        Vector128<byte> second = Vector128.ConditionalSelect(escapes, letters, lastBits);
        second = Vector128.ConditionalSelect(three, Vector128.ConditionalSelect(six, upperBits, mark), second);

        return ref Unsafe.Subtract(ref WriteSixteen(first, second, lastBits, more, ref target), surplus);
    }

    // Writes the first byte of each of 16 characters, and as many of the others as more says.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ref byte WriteSixteen(Vector128<byte> first, Vector128<byte> second, Vector128<byte> third, Vector128<byte> more, ref byte target)
    {
        Vector128<ulong> allPlaces = PlacesOf(more).AsUInt64();
        ulong places = allPlaces.ToScalar(), lastPlaces = allPlaces.GetElement(1);

        (Vector128<ushort> firstTwo, Vector128<ushort> lastTwo) = (ZipLow(first, second).AsUInt16(), ZipHigh(first, second).AsUInt16());
        (Vector128<ushort> firstThird, Vector128<ushort> lastThird) = (ZipLow(third, third).AsUInt16(), ZipHigh(third, third).AsUInt16());
        target = ref WriteFour(ZipLow(firstTwo, firstThird), places, ref target);
        target = ref WriteFour(ZipHigh(firstTwo, firstThird), places >> 32, ref target);
        target = ref WriteFour(ZipLow(lastTwo, lastThird), lastPlaces, ref target);
        return ref WriteFour(ZipHigh(lastTwo, lastThird), lastPlaces >> 32, ref target);
    }

    // For each four characters their place in Packings, in the lowest byte.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector128<uint> PlacesOf(Vector128<byte> more)
    {
        Vector128<byte> digits = Vector128.Create(1 | 3 << 8 | 9 << 16 | 27 << 24).AsByte();
        if (Ssse3.IsSupported)
            return Sse2.MultiplyAddAdjacent(Ssse3.MultiplyAddAdjacent(more, digits.AsSByte()), Vector128<short>.One).AsUInt32();
        if (AdvSimd.IsSupported)
            return AdvSimd.AddPairwiseWidening(AdvSimd.AddPairwiseWidening(more * digits));
        Vector128<ushort> twos = more.AsUInt16();
        twos = (twos + (twos >> 7) + (twos >> 8)) & Vector128.Create((ushort)0xFF);
        Vector128<uint> fours = twos.AsUInt32();
        return fours + (fours >> 13) + (fours >> 16);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ref byte WriteFour(Vector128<byte> characters, ulong places, ref byte target)
    {
        ref Vector128<byte> packings = ref Unsafe.As<byte, Vector128<byte>>(ref MemoryMarshal.GetReference(Packings));
        nuint place = (nuint)(places & 127);
        Vector128.ShuffleNative(characters, Unsafe.Add(ref packings, place)).StoreUnsafe(ref target);
        return ref Unsafe.Add(ref target, (nuint)Unsafe.Add(ref MemoryMarshal.GetReference(Lengths), place));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector128<byte> ZipLow(Vector128<byte> even, Vector128<byte> odd)
    {
        if (Sse2.IsSupported)
            return Sse2.UnpackLow(even, odd);
        if (AdvSimd.Arm64.IsSupported)
            return AdvSimd.Arm64.ZipLow(even, odd);
        return (Vector128.WidenLower(even) | Vector128.WidenLower(odd) << 8).AsByte();
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector128<byte> ZipHigh(Vector128<byte> even, Vector128<byte> odd)
    {
        if (Sse2.IsSupported)
            return Sse2.UnpackHigh(even, odd);
        if (AdvSimd.Arm64.IsSupported)
            return AdvSimd.Arm64.ZipHigh(even, odd);
        return (Vector128.WidenUpper(even) | Vector128.WidenUpper(odd) << 8).AsByte();
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector128<byte> ZipLow(Vector128<ushort> even, Vector128<ushort> odd)
    {
        if (Sse2.IsSupported)
            return Sse2.UnpackLow(even, odd).AsByte();
        if (AdvSimd.Arm64.IsSupported)
            return AdvSimd.Arm64.ZipLow(even, odd).AsByte();
        return (Vector128.WidenLower(even) | Vector128.WidenLower(odd) << 16).AsByte();
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector128<byte> ZipHigh(Vector128<ushort> even, Vector128<ushort> odd)
    {
        if (Sse2.IsSupported)
            return Sse2.UnpackHigh(even, odd).AsByte();
        if (AdvSimd.Arm64.IsSupported)
            return AdvSimd.Arm64.ZipHigh(even, odd).AsByte();
        return (Vector128.WidenUpper(even) | Vector128.WidenUpper(odd) << 16).AsByte();
    }
}
