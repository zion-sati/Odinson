using System.Buffers;
using System.Buffers.Text;
using System.ComponentModel;
using System.Text;

namespace Odinson.Formats;

/// <summary>For generated code: enums that JSON holds by name.</summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public static class JsonEnum
{
    /// <summary>Reads a name, several with commas between them, or a number.</summary>
    public static ulong Read(ref JsonReader reader, scoped JsonEnumNames names)
    {
        if (!reader.IsAtString())
            return names.IsSigned ? (ulong)reader.ReadSigned((long)names.Maximum) : reader.ReadUnsigned(names.Maximum);
        return Parse(ref reader, reader.ReadText(), names);
    }

    /// <summary>Reads the same where an enum has many names.</summary>
    /// <param name="reader">The reader.</param>
    /// <param name="names">The names.</param>
    /// <param name="places">Where each name is found. Their count is a power of two, and at least half are free.</param>
    /// <param name="multiplier">What the places were worked out with.</param>
    public static ulong Read(ref JsonReader reader, scoped JsonEnumNames names, scoped ReadOnlySpan<ushort> places, ulong multiplier)
    {
        if (!reader.IsAtString())
            return Read(ref reader, names);
        ReadOnlySpan<byte> text = reader.ReadText();
        return names.TryFind(text, places, multiplier, out ulong value) ? value : Parse(ref reader, text, names);
    }

    /// <summary>Reads the same as the name of a member and its colon, where an enum has many names.</summary>
    /// <param name="reader">The reader.</param>
    /// <param name="names">The names.</param>
    /// <param name="places">Where each name is found. Their count is a power of two, and at least half are free.</param>
    /// <param name="multiplier">What the places were worked out with.</param>
    public static ulong ReadKey(ref JsonReader reader, scoped JsonEnumNames names, scoped ReadOnlySpan<ushort> places, ulong multiplier)
    {
        ReadOnlySpan<byte> text = reader.ReadKeyText();
        return names.TryFind(text, places, multiplier, out ulong value) ? value : Parse(ref reader, text, names);
    }

    /// <summary>Reads the same as the name of a member and its colon.</summary>
    public static ulong ReadKey(ref JsonReader reader, scoped JsonEnumNames names) => Parse(ref reader, reader.ReadKeyText(), names);

    /// <summary>Writes the value's name, the names that it consists of, or a number. The names are escaped already.</summary>
    public static void Put(ref JsonWriter writer, ulong value, scoped JsonEnumNames names)
    {
        if (!TryPutNames(ref writer, value, names))
            PutNumber(ref writer, value, names);
    }

    /// <summary>Writes the same as the name of a member and its colon.</summary>
    public static void PutKey(ref JsonWriter writer, ulong value, scoped JsonEnumNames names)
    {
        if (!TryPutNames(ref writer, value, names))
        {
            writer.PutRaw("\""u8);
            PutNumber(ref writer, value, names);
            writer.PutRaw("\""u8);
        }

        writer.PutRaw(":"u8);
    }

    private static ulong Parse(ref JsonReader reader, ReadOnlySpan<byte> text, scoped JsonEnumNames names)
    {
        if (names.TryFind(text, out ulong value))
            return value;
        text = Trim(text);
        if (TryParseNames(text, names, out value) || TryParseNumber(text, names, out value))
            return value;
        reader.FailValue();
        return 0;
    }

    // Even one name with a comma after it.
    private static bool TryParseNames(ReadOnlySpan<byte> text, scoped JsonEnumNames names, out ulong value)
    {
        value = 0;
        do
        {
            int comma = text.IndexOf((byte)',');
            ReadOnlySpan<byte> name = Trim(comma < 0 ? text : text[..comma]);
            if (!names.TryFind(name, out ulong part) && !names.TryFindInAnyCase(name, out part))
                return false;
            value |= part;
            text = comma < 0 ? default : Trim(text[(comma + 1)..]);
        }
        while (!text.IsEmpty);
        return true;
    }

    private static bool TryParseNumber(ReadOnlySpan<byte> text, scoped JsonEnumNames names, out ulong value)
    {
        int length;
        if (!names.IsSigned)
        {
            if (text.StartsWith("+"u8))
                text = text[1..];
            return Utf8Parser.TryParse(text, out value, out length) && length == text.Length && value <= names.Maximum;
        }

        bool isNumber = Utf8Parser.TryParse(text, out long number, out length) && length == text.Length;
        value = (ulong)number;
        return isNumber && number <= (long)names.Maximum && number >= ~(long)names.Maximum;
    }

    // White space of any alphabet.
    private static ReadOnlySpan<byte> Trim(ReadOnlySpan<byte> text)
    {
        while (Rune.DecodeFromUtf8(text, out Rune first, out int length) == OperationStatus.Done && Rune.IsWhiteSpace(first))
            text = text[length..];
        while (Rune.DecodeLastFromUtf8(text, out Rune last, out int length) == OperationStatus.Done && Rune.IsWhiteSpace(last))
            text = text[..^length];
        return text;
    }

    private static bool TryPutNames(ref JsonWriter writer, ulong value, scoped JsonEnumNames names)
    {
        for (int i = names.StartOf(value); i < names.Count; i++)
        {
            if (names.ValueAt(i) == value)
            {
                writer.PutRaw("\""u8);
                writer.PutRaw(names.NameAt(i));
                writer.PutRaw("\""u8);
                return true;
            }
        }

        if (value == 0 || !names.CanCombine || Without(value, names) != 0)
            return false;

        writer.PutRaw("\""u8);
        ulong rest = value;
        for (int i = 0; rest != 0; i++)
        {
            if (!Has(rest, names.ValueAt(i)))
                continue;
            if (rest != value)
                writer.PutRaw(", "u8);
            writer.PutRaw(names.NameAt(i));
            rest &= ~names.ValueAt(i);
        }

        writer.PutRaw("\""u8);
        return true;
    }

    // What is left of a value without the names that it consists of.
    private static ulong Without(ulong value, scoped JsonEnumNames names)
    {
        for (int i = 0; i < names.Count; i++)
        {
            if (Has(value, names.ValueAt(i)))
                value &= ~names.ValueAt(i);
        }

        return value;
    }

    // A name for 0 comes after the others, so it is never one of several.
    private static bool Has(ulong value, ulong part) => (value & part) == part;

    private static void PutNumber(ref JsonWriter writer, ulong value, scoped JsonEnumNames names)
    {
        if (names.IsSigned)
            writer.PutSigned((long)value);
        else
            writer.PutUnsigned(value);
    }
}
