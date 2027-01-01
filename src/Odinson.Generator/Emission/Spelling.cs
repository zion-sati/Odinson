using System;
using System.Text;
using Odinson.Writing;

namespace Odinson.Generator.Emission;

// How a type's names and strings are written: with the usual escapes or with as few as UseRelaxedEscaping leaves.
internal sealed class Spelling(bool isRelaxed)
{
    // The writer's method for a string, and that for one or null.
    public string PutString => isRelaxed ? "PutRelaxedString" : "PutString";

    public string PutStringOrNull => isRelaxed ? "PutRelaxedStringOrNull" : "PutStringOrNull";

    public string PutChar(string expression) =>
        isRelaxed ? $"writer.PutRelaxedString([{expression}]);" : $"global::Odinson.Formats.JsonFormat.PutChar(ref writer, {expression});";

    // The library's method for the members that a type does not know but keeps.
    public string WriteExtraMembers => isRelaxed ? "WriteRelaxed" : "Write";

    // The name in quotes with its colon.
    public string Quote(string name) => $"\"{Escape(name)}\":";

    // The text as the writer escapes strings.
    public string Escape(string text)
    {
        var json = new StringBuilder();
        Span<byte> escape = stackalloc byte[CharacterEscaper.MaxLength];
        ReadOnlySpan<char> rest = text.AsSpan();
        while (!rest.IsEmpty)
        {
            if (isRelaxed ? RelaxedEscaper.IsPlain(rest[0]) : CharacterEscaper.IsSafe(rest[0]))
            {
                json.Append(rest[0]);
                rest = rest.Slice(1);
                continue;
            }

            int read = isRelaxed ? RelaxedEscaper.Escape(rest, escape, out int length) : CharacterEscaper.Escape(rest, escape, out length);
            foreach (byte letter in escape.Slice(0, length))
                json.Append((char)letter);
            rest = rest.Slice(read);
        }

        return json.ToString();
    }
}
