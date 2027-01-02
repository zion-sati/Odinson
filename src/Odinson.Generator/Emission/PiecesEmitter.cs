using System.Linq;
using Odinson.Generator.Model;

namespace Odinson.Generator.Emission;

// Writes the method that begins an object that is too large for a buffer. It only says which members can be large, and how their
// values begin.
internal sealed class PiecesEmitter(CodeWriter code, PieceStarts starts, NameCalls names, TypeModel type)
{
    private const string Method = "StartLargeMember";

    // head declares the method. False if the object is always read as a whole.
    public bool TryEmit(string head)
    {
        MemberModel[] large = [.. type.Members.Where(member => member.Read != ReadMode.None && starts.Start(member.Value) is not null)];
        if (large.Length == 0 || type.IsListed)
            return false;
        code.Line();
        // Not kept: a small program has little use for what it makes once for a large document.
        code.Line($"{head} => new global::Odinson.Documents.JsonObjectPieces(new global::Odinson.Documents.JsonMemberStart({Method}));");
        code.Line();
        code.Open($"private static global::Odinson.Documents.JsonPieces {Method}(global::System.ReadOnlySpan<byte> name)");
        foreach (MemberModel member in large)
        {
            code.Line($"if ({names.Match(member.JsonName)})");
            code.Line($"    return {starts.Start(member.Value)};");
        }

        code.Line("return null;");
        code.Close();
        return true;
    }
}
