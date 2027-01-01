using System.Linq;
using Odinson.Generator.Model;

namespace Odinson.Generator.Emission;

// Writes WriteJson, or WriteJsonMembers for a listed type, which gets the member that says the type. As soon as one member is always written, the commas after it are known and part of the names.
internal sealed class WriteMethodEmitter(CodeWriter code, ValueWriteEmitter values, Spelling spelling, TypeModel type)
{
    private readonly NestingCalls _nesting = new(type.IgnoresCycles && !type.IsValueType);
    private readonly string _self = type.Self;

    public void Emit()
    {
        MemberModel[] members = [.. type.Members.Where(static member => member.Write != WriteMode.Never)];
        if (type.IsListed)
        {
            code.Open($"internal {(type.HidesListedWriting ? "new " : "")}void WriteJsonMembers(ref global::Odinson.JsonWriter writer, scoped global::System.ReadOnlySpan<byte> kind)");
        }
        else
        {
            code.Line("/// <summary>Writes the value.</summary>");
            code.Open($"public {(type.HidesBaseMethods ? "new " : "")}void WriteJson(ref global::Odinson.JsonWriter writer)");
        }

        code.Line($"if (!{_nesting.Start('{', _self)})");
        code.Line("    return;");

        int certain = System.Array.FindIndex(members, static member => member.Write == WriteMode.Always);
        int count = members.Length + (type.ExtraMembers is null ? 0 : 1);
        bool asks = type.IsListed ? count > 0 : count > 1 && certain != 0;
        if (type.IsListed)
            code.Line("writer.PutRaw(kind);");
        if (asks)
            code.Line($"bool isFirst = {(type.IsListed ? "kind.IsEmpty" : "true")};");
        code.Line();
        for (int i = 0; i < members.Length; i++)
        {
            Comma comma = i == 0 && !type.IsListed ? Comma.Never : certain >= 0 && i > certain ? Comma.Always : Comma.Unknown;
            EmitMember(members[i], $"kept{i}", comma, clearsFirst: asks && comma != Comma.Always && i != certain && i + 1 < count);
        }

        if (type.ExtraMembers is { } extra)
        {
            string isFirst = certain >= 0 ? "false" : asks ? "isFirst" : "true";
            code.Line($"global::Odinson.Formats.JsonExtraMembers.{spelling.WriteExtraMembers}(ref writer, {_self}.{extra.ClrName}, isFirst: {isFirst});");
        }

        code.Line();
        code.Line($"{_nesting.End('}')};");
        code.Close();
    }

    // The variable needs a name of its own, as it belongs to the whole method.
    private void EmitMember(MemberModel member, string kept, Comma comma, bool clearsFirst)
    {
        string expression = $"{_self}.{member.ClrName}";
        code.Open(member.Write switch
        {
            // What contains itself is null.
            WriteMode.WhenNotNull when type.IgnoresCycles && member.Value is { CanHoldObjects: true, Kind: not (ValueKind.Nullable or ValueKind.Converted) } =>
                $"if ({expression} is {{ }} {kept} && !writer.IsOpen({kept}))",
            WriteMode.WhenNotNull => $"if ({expression} is {{ }} {kept})",
            WriteMode.WhenNotDefault => $"if (!global::System.Collections.Generic.EqualityComparer<{member.Value.TypeName}>.Default.Equals({expression}, default))",
            _ => "",
        });
        string name = spelling.Quote(member.JsonName);
        code.Line(comma switch
        {
            Comma.Never => $"writer.PutRaw({Literals.Utf8(name)});",
            Comma.Always => $"writer.PutRaw({Literals.Utf8($",{name}")});",
            _ => $"writer.PutRaw(isFirst ? {Literals.Utf8(name)} : {Literals.Utf8($",{name}")});",
        });
        if (clearsFirst)
            code.Line("isFirst = false;");
        if (member.Write == WriteMode.WhenNotNull)
            values.WritePresent(member.Value, kept);
        else
            values.Write(member.Value, expression);
        code.Close();
    }

    private enum Comma
    {
        Never,
        Always,
        Unknown,
    }
}
