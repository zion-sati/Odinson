using System.Collections.Generic;
using System.Linq;
using System.Text;
using Odinson.Generator.Model;
using Odinson.Reading;

namespace Odinson.Generator.Emission;

// The calls that find a type's members by their names: exactly, or whatever the case of the letters.
internal sealed class NameCalls(Spelling spelling, TypeModel type)
{
    private const string Names = "global::Odinson.Formats.JsonNames";

    // Both cases of a letter outside of ASCII can have different lengths and first bytes.
    private const ulong Everything = ulong.MaxValue;

    // Whether only names of one length, in bytes, can match this one.
    public bool HasOneLength(string name) => !type.IgnoresCase || IsAscii(name);

    public string Match(string name) =>
        !type.IgnoresCase ? $"global::System.MemoryExtensions.SequenceEqual(name, {Literals.Utf8(name)})"
        : IsAscii(name) ? $"{Names}.MatchInAnyCase(name, {Literals.Utf8(name)})"
        : $"{Names}.MatchInAnyCase(name, {Literals.Text(name)})";

    // Reads the name if it stands here as it is usually written, with what comes before it.
    public string TryRead(string name, string before = "")
    {
        string text = before + spelling.Quote(name);
        return $"reader.{(FindsInAnyCase(text) ? "TryReadNameInAnyCase" : "TryReadName")}({Literals.Utf8(text)})";
    }

    public ulong Filter(IEnumerable<string> names) => names.Aggregate(0UL, Add);

    // An escape is no name's letter: \N is not \n. And the name that says which derived type an object is stays exact, so that
    // a member may differ from it in case.
    private bool FindsInAnyCase(string text) => type is { IgnoresCase: true, IsListed: false } && IsAscii(text) && !text.Contains('\\');

    private ulong Add(ulong filter, string name)
    {
        if (!HasOneLength(name))
            return Everything;
        string[] spellings = type.IgnoresCase ? [name.ToLowerInvariant(), name.ToUpperInvariant()] : [name];
        return spellings.Aggregate(filter, static (all, spelling) => NameFilter.Add(all, Encoding.UTF8.GetBytes(spelling)));
    }

    private static bool IsAscii(string text) => text.All(static letter => letter < 0x80);
}
