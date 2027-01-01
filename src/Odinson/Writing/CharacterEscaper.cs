using System;
using System.Runtime.CompilerServices;

namespace Odinson.Writing;

// Which characters a string may hold as they are, and what stands for the others. These are the choices of
// System.Text.Json's default encoder, whose output is safe inside HTML and is all ASCII.
internal static class CharacterEscaper
{
    // The longest escape: a surrogate pair.
    public const int MaxLength = 12;

    private const ulong SafeFrom0 =
        ~0UL << ' ' & ~(1UL << '"' | 1UL << '&' | 1UL << '\'' | 1UL << '+' | 1UL << '<' | 1UL << '>');

    private const ulong SafeFrom64 = ~(1UL << '\\' - 64 | 1UL << '`' - 64 | 1UL << 127 - 64);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool IsSafe(char character) =>
        character < 128 && ((character < 64 ? SafeFrom0 : SafeFrom64) >> (character & 63) & 1) != 0;

    // The same for bytes. One outside ASCII never is.
    public static bool AreSafe(ReadOnlySpan<byte> text)
    {
        foreach (byte character in text)
        {
            if (!IsSafe((char)character))
                return false;
        }

        return true;
    }

    // Writes what stands for the first character of text, or for the two of a surrogate pair. The result is how many
    // characters it stands for. The destination holds MaxLength bytes.
    public static int Escape(ReadOnlySpan<char> text, Span<byte> destination, out int length)
    {
        char first = text[0];
        byte letter = Letter(first);
        if (letter != 0)
        {
            destination[0] = (byte)'\\';
            destination[1] = letter;
            length = 2;
            return 1;
        }

        length = WriteCodeUnit(first, destination);
        if (!char.IsSurrogate(first))
            return 1;

        if (text.Length > 1 && char.IsSurrogatePair(first, text[1]))
        {
            length += WriteCodeUnit(text[1], destination.Slice(length));
            return 2;
        }

        length = WriteCodeUnit('\uFFFD', destination);
        return 1;
    }

    // The letter of an escape of two characters, or 0.
    public static byte Letter(char character) => character switch
    {
        '\\' => (byte)'\\',
        '\b' => (byte)'b',
        '\f' => (byte)'f',
        '\n' => (byte)'n',
        '\r' => (byte)'r',
        '\t' => (byte)'t',
        _ => 0,
    };

    // \u and four digits.
    public static int WriteCodeUnit(char unit, Span<byte> destination)
    {
        ReadOnlySpan<byte> digits = "0123456789ABCDEF"u8;
        destination[0] = (byte)'\\';
        destination[1] = (byte)'u';
        destination[2] = digits[unit >> 12];
        destination[3] = digits[unit >> 8 & 15];
        destination[4] = digits[unit >> 4 & 15];
        destination[5] = digits[unit & 15];
        return 6;
    }
}
