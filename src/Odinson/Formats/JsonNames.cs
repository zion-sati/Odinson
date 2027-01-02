using System.Buffers;
using System.ComponentModel;
using System.Text.Unicode;
using Odinson.Reading;

namespace Odinson.Formats;

/// <summary>For generated code: compares names whatever the case of their letters.</summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public static class JsonNames
{
    private const int LongestOnStack = 128;

    // A UTF-16 character takes up to three bytes in UTF-8.
    private const int MostBytes = 3;

    /// <summary>Compares a name with one that is ASCII.</summary>
    public static bool MatchInAnyCase(ReadOnlySpan<byte> name, ReadOnlySpan<byte> wanted) => AnyCase.Equals(name, wanted);

    /// <summary>Compares a name with any other. Which letters are equal is what <see cref="StringComparison.OrdinalIgnoreCase"/> says.</summary>
    public static bool MatchInAnyCase(ReadOnlySpan<byte> name, string wanted)
    {
        // Both cases of a letter have as many characters, but not always as many bytes.
        if (name.Length < wanted.Length || name.Length > wanted.Length * MostBytes)
            return false;
        Span<char> text = wanted.Length <= LongestOnStack ? stackalloc char[LongestOnStack] : new char[wanted.Length];
        return Utf8.ToUtf16(name, text[..wanted.Length], out _, out int length, replaceInvalidSequences: false) == OperationStatus.Done &&
            length == wanted.Length && text[..length].Equals(wanted, StringComparison.OrdinalIgnoreCase);
    }
}
