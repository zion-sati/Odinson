using System.Globalization;
using System.Linq;
using Odinson.Generator.Model;

namespace Odinson.Generator.Emission;

// Writes ReadJson and WriteJson of a type that has a list of derived types or is in one. With a list they choose the
// type's own methods for members or those of a derived type. Without one there is nothing to choose.
internal sealed class ListedMethodEmitter(CodeWriter code, Spelling spelling, TypeModel type)
{
    private const string Kind = "global::Odinson.Formats.JsonKind";
    private const string Nothing = "return default!;";

    private readonly DerivedTypeModel[] _types = [.. type.DerivedTypes?.Types ?? default];
    private readonly string _memberName = type.DerivedTypes?.MemberName ?? string.Empty;
    private readonly string _new = type.HidesBaseMethods ? "new " : "";

    public void Emit()
    {
        code.Line("/// <summary>Reads one value that is not null. After an error the result means nothing.</summary>");
        code.Open($"public static {_new}{type.TypeName} ReadJson(ref global::Odinson.JsonReader reader)");
        if (type.DerivedTypes is { } derived)
            EmitRead(derived);
        else
            code.Line("return ReadJsonMembers(ref reader, default);");
        code.Close();
        code.Line();

        code.Line("/// <summary>Writes the value.</summary>");
        code.Open($"public {_new}void WriteJson(ref global::Odinson.JsonWriter writer)");
        if (type.DerivedTypes is not null)
            EmitWrite(type.DerivedTypes.Unlisted);
        else
            code.Line("this.WriteJsonMembers(ref writer, default);");
        code.Close();
        code.Line();
    }

    private void EmitRead(DerivedTypesModel derived)
    {
        string expected = $"new {Kind}({Literals.Utf8(_memberName)})";
        code.Line($"global::System.ReadOnlySpan<byte> kind = {Kind}.Find(ref reader, {Literals.Utf8(_memberName)});");
        foreach (DerivedTypeModel item in _types.Where(static item => item is { HasName: true, IsAbstract: false }))
        {
            code.Line($"if (global::System.MemoryExtensions.SequenceEqual(kind, {Literals.Utf8(item.Text is null ? Number(item) : $"\"{item.Text}\"")}))");
            code.Line($"    return {item.TypeName}.ReadJsonMembers(ref reader, {expected});");
        }

        if (!derived.IgnoresUnknownNames)
        {
            code.Open("if (!kind.IsEmpty)");
            code.Line("reader.FailKind(kind);");
            code.Line(Nothing);
            code.Close();
        }

        if (type.IsAbstract)
        {
            code.Line("reader.FailNoKind();");
            code.Line(Nothing);
        }
        else
        {
            code.Line($"return ReadJsonMembers(ref reader, {expected});");
        }
    }

    private void EmitWrite(UnlistedTypeHandling unlisted)
    {
        // The nearest type is the first one that fits if every type comes before those that it derives from.
        bool byNearest = unlisted == UnlistedTypeHandling.WriteAsNearest;
        DerivedTypeModel[] others = [.. _types.Where(static item => !item.IsOwner).OrderByDescending(item => byNearest ? item.Depth : 0)];
        for (int i = 0; i < others.Length; i++)
        {
            code.Open(byNearest ? $"if (this is {others[i].TypeName} derived{i})" : $"if (this.GetType() == typeof({others[i].TypeName}))");
            code.Line($"{(byNearest ? $"derived{i}" : $"(({others[i].TypeName})this)")}.WriteJsonMembers(ref writer, {Member(others[i])});");
            code.Line("return;");
            code.Close();
            code.Line();
        }

        string itself = $"this.WriteJsonMembers(ref writer, {Member(_types.FirstOrDefault(static item => item.IsOwner))});";
        if (unlisted != UnlistedTypeHandling.Fail)
        {
            code.Line(itself);
        }
        else if (type.IsAbstract)
        {
            code.Line("writer.FailKind();");
        }
        else
        {
            code.Line($"if (this.GetType() == typeof({type.TypeName}))");
            code.Line($"    {itself}");
            code.Line("else");
            code.Line("    writer.FailKind();");
        }
    }

    private string Member(DerivedTypeModel? item) => item is not { HasName: true }
        ? "default"
        : Literals.Utf8(spelling.Quote(_memberName) + (item.Text is null ? Number(item) : $"\"{spelling.Escape(item.Text)}\""));

    private static string Number(DerivedTypeModel item) => item.Number!.Value.ToString(CultureInfo.InvariantCulture);
}
