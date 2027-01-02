using System.Collections.Generic;
using System.Linq;
using Odinson.Generator.Model;

namespace Odinson.Generator.Emission;

// Writes ReadJson, or ReadJsonMembers for a listed type, whose ReadJson finds out first which type comes. A type with a plain constructor is made first and then filled. Otherwise the values wait in variables
// until all are read, and flags tell which ones came.
internal sealed class ReadMethodEmitter(CodeWriter code, ValueReadEmitter values, Spelling spelling, TypeModel type)
{
    private const string Failed = "if (reader.Failed)";
    private const string ExtraMembers = "global::Odinson.Formats.JsonExtraMembers";
    private const string Nothing = "return default!;";

    private readonly bool _isMadeFirst = !type.HasConstructorParameters && !type.Members.Any(static member => member.Read == ReadMode.Initializer);
    private readonly MemberVariables _variables = new(type.ExtraMembers is null ? type.Members : type.Members.Append(type.ExtraMembers));

    private readonly NameCalls _names = new(spelling, type);

    // They only make a difference where an unknown member is not simply skipped.
    private readonly string[] _unread = type.RejectsUnknownMembers || type.ExtraMembers is not null ? [.. type.UnreadNames] : [];

    public void Emit()
    {
        MemberModel[] members = [.. type.Members.Where(static member => member.Read != ReadMode.None)];
        if (type.IsListed)
        {
            code.Open($"internal static {(type.HidesListedReading ? "new " : "")}{type.TypeName} ReadJsonMembers(ref global::Odinson.JsonReader reader, global::Odinson.Formats.JsonKind kind)");
        }
        else if (type.Extensions is not null)
        {
            code.Open($"internal static {type.TypeName} ReadJsonValue(ref global::Odinson.JsonReader reader)");
        }
        else
        {
            code.Line("/// <summary>Reads one value that is not null. After an error the result means nothing.</summary>");
            code.Open($"public static {(type.HidesBaseMethods ? "new " : "")}{type.TypeName} ReadJson(ref global::Odinson.JsonReader reader)");
        }

        DeclareVariables(members);
        EmitLoop(members);
        EmitRequiredCheck(members);
        EmitResult(members);
        code.Close();
    }

    // They stand beside the method.
    public void EmitInitSetters()
    {
        foreach (MemberModel member in type.Members.Where(static member => member.InitSetter is not null))
            EmitInitSetter(member, member.InitSetter!);
        if (type.ExtraMembers is { InitSetter: { } setter } extra)
            EmitInitSetter(extra, setter);
    }

    private void DeclareVariables(MemberModel[] members)
    {
        if (_isMadeFirst)
            code.Line($"var result = new {type.TypeName}();");
        foreach (MemberModel member in members)
        {
            if (!_isMadeFirst)
                code.Line($"{member.Value.TypeName} {_variables.Value(member)} = {member.DefaultValue};");
            if (NeedsFlag(member))
                code.Line($"bool {_variables.Flag(member)} = false;");
        }

        if (type.ExtraMembers is not null)
            code.Line("global::System.Collections.Generic.Dictionary<string, global::Odinson.JsonAny>? extra = null;");
    }

    private void EmitLoop(MemberModel[] members)
    {
        if (SkipsToNames(members))
        {
            EmitJumps(members);
            return;
        }

        code.Open("for (bool more = reader.StartObject(); more; more = reader.NextMember())");
        if (members.Length + _unread.Length == 0 && type.ExtraMembers is null && !type.IsListed)
        {
            code.Line("reader.ReadName();");
        }
        else
        {
            if (members.Length > 0)
                EmitFirst(members[0]);
            code.Line("global::System.ReadOnlySpan<byte> name = reader.ReadName();");
            // A member may have that name in another case.
            if (type is { IsListed: true, IgnoresCase: true })
                EmitKind();
            if (members.Length > 0)
                EmitSwitch(members);
            foreach (string name in _unread)
                EmitUnread(name);
            if (type is { IsListed: true, IgnoresCase: false })
                EmitKind();
        }

        code.Line();
        code.Line(type.RejectsUnknownMembers ? "reader.FailUnknown();"
            : type.ExtraMembers is not null ? $"{ExtraMembers}.Read(ref reader, name, ref extra);"
            : "reader.Skip();");
        if (members.Length > 0)
        {
            code.Line("continue;");
            EmitMembers(members, "continue;");
        }

        code.Close();
        code.Line();
    }

    // Members that no one wants often come in a row. The reader goes past all of them, from a value or from a value's end.
    // The loop has one entrance, and the reader keeps the name. WebAssembly has no free jumps and no addresses of locals, so a
    // second entrance or an out parameter would take much code there.
    private void EmitJumps(MemberModel[] members)
    {
        ulong filter = _names.Filter(members.Select(static member => member.JsonName));
        code.Open("if (reader.StartObject())");
        code.Line($"bool isFirst = {_names.TryRead(members[0].JsonName)};");
        code.Line("if (!isFirst)");
        code.Line("    reader.ReadName();");
        code.Line();
        code.Open("while (true)");
        code.Open("if (isFirst)");
        code.Line("isFirst = false;");
        code.Line($"goto {_variables.Label(members[0])};");
        code.Close();
        code.Line();
        code.Line("global::System.ReadOnlySpan<byte> name = reader.Name;");
        EmitSwitch(members);
        code.Line();
        code.Line($"if (reader.SkipToName(0x{filter:X}))");
        code.Line("    continue;");
        code.Line("break;");
        EmitMembers(members, "goto Next;");
        code.Line();
        if (members.Length > 1)
            code.Line("Next:");
        code.Line($"if (!reader.NextName(0x{filter:X}))");
        code.Line("    break;");
        code.Close();
        code.Close();
        code.Line();
    }

    private bool SkipsToNames(MemberModel[] members) => members.Length > 0 && !type.IsListed && !type.RejectsUnknownMembers && type.ExtraMembers is null;

    private void EmitSwitch(MemberModel[] members)
    {
        MemberModel[] ofOneLength = [.. members.Where(member => _names.HasOneLength(member.JsonName))];
        if (ofOneLength.Length > 0)
        {
            code.Open("switch (name.Length)");
            foreach (IGrouping<int, MemberModel> sameLength in ofOneLength.GroupBy(static member => System.Text.Encoding.UTF8.GetByteCount(member.JsonName)).OrderBy(static group => group.Key))
            {
                code.Line($"case {sameLength.Key}:");
                code.Indent();
                foreach (MemberModel member in sameLength)
                    EmitMatch(member);
                code.Line("break;");
                code.Unindent();
            }

            code.Close();
        }

        foreach (MemberModel member in members.Except(ofOneLength))
            EmitMatch(member);
    }

    private void EmitMatch(MemberModel member)
    {
        code.Line($"if ({_names.Match(member.JsonName)})");
        code.Line($"    goto {_variables.Label(member)};");
    }

    private void EmitKind()
    {
        code.Line("if (kind.Skip(ref reader, name))");
        code.Line("    continue;");
    }

    // Most documents have the members in the type's order and no spaces. So the first name is compared as it stands, and each
    // member's code goes on into the next one's if its name follows. For everything else the loop finds the member by its name.
    private void EmitFirst(MemberModel member)
    {
        code.Line($"if ({_names.TryRead(member.JsonName)})");
        code.Line($"    goto {_variables.Label(member)};");
        code.Line();
    }

    private void EmitMembers(MemberModel[] members, string otherwise)
    {
        for (int index = 0; index < members.Length; index++)
        {
            code.Line();
            code.Line($"{_variables.Label(members[index])}:");
            EmitMember(members[index]);
            if (index + 1 < members.Length)
            {
                code.Line($"if (!{_names.TryRead(members[index + 1].JsonName, before: ",")})");
                code.Line($"    {otherwise}");
            }
        }
    }

    private void EmitMember(MemberModel member)
    {
        code.Open("");
        string value = values.Read(member.Value);
        if (!_isMadeFirst)
        {
            code.Line($"{_variables.Value(member)} = {value};");
        }
        else if (member.IsPlain)
        {
            code.Line(Assign(member, value));
        }
        else
        {
            // The setter is the user's code, which must not see a value that was never there, such as 1 for 1.5.
            code.Line($"{member.Value.TypeName} {_variables.Value(member)} = {value};");
            code.Line("if (!reader.EndMember())");
            code.Line($"    {Nothing}");
            code.Line(Assign(member, _variables.Value(member)));
        }

        if (NeedsFlag(member))
            code.Line($"{_variables.Flag(member)} = true;");
        code.Close();
    }

    private void EmitUnread(string name)
    {
        code.Open($"if ({_names.Match(name)})");
        code.Line("reader.Skip();");
        code.Line("continue;");
        code.Close();
    }

    private void EmitRequiredCheck(MemberModel[] members)
    {
        MemberModel[] required = [.. members.Where(static member => member.IsRequired)];
        if (required.Length == 0)
            return;
        code.Line($"if (!({string.Join(" && ", required.Select(_variables.Flag))}))");
        code.Line($"    reader.FailMissing({string.Join(", ", required.Select(member => $"{_variables.Flag(member)} ? null : {Literals.Text(member.JsonName)}"))});");
    }

    private void EmitResult(MemberModel[] members)
    {
        if (_isMadeFirst)
        {
            EmitExtraMembers();
            code.Line("return result;");
            return;
        }

        code.Line(Failed);
        code.Line($"    {Nothing}");
        string arguments = string.Join(", ", members.Where(static member => member.Read == ReadMode.Constructor).Select(member => (member.ParameterIndex, Value: _variables.Value(member)))
            .Concat(type.ConstantArguments.Select(static argument => (argument.ParameterIndex, argument.Value)))
            .OrderBy(static argument => argument.ParameterIndex).Select(static argument => argument.Value));
        string initializers = string.Join(", ", members.Where(static member => member.Read == ReadMode.Initializer).Select(member => $"{member.ClrName} = {_variables.Value(member)}"));
        code.Line($"var result = new {type.TypeName}({arguments}){(initializers.Length == 0 ? "" : $" {{ {initializers} }}")};");
        foreach (MemberModel member in members.Where(static member => member.Read == ReadMode.Assignment))
        {
            code.Line($"if ({_variables.Flag(member)})");
            code.Line($"    {Assign(member, _variables.Value(member))}");
        }

        EmitExtraMembers();
        code.Line("return result;");
    }

    // The object keeps a dictionary that it made itself.
    private void EmitExtraMembers()
    {
        if (type.ExtraMembers is not { } member)
            return;
        code.Open("if (extra is not null && !reader.Failed)");
        code.Line($"if (result.{member.ClrName} is {{ }} present)");
        code.Line($"    {ExtraMembers}.Add(extra, present);");
        code.Line("else");
        code.Line($"    {Assign(member, "extra")}");
        code.Close();
    }

    // An init-only setter may only be called if its value came. An object initializer would always call it, and so
    // overwrite the value that the type itself gives the member.
    private void EmitInitSetter(MemberModel member, InitSetterModel setter)
    {
        code.Line();
        if (setter.Parameters.Length > 0)
            code.Open($"private static class SetterOf{_variables.Name(member)}{setter.Parameters}{setter.Constraints}");
        code.Line($"[global::System.Runtime.CompilerServices.UnsafeAccessor(global::System.Runtime.CompilerServices.UnsafeAccessorKind.Method, Name = \"set_{member.ClrName.TrimStart('@')}\")]");
        code.Line($"{(setter.Parameters.Length > 0 ? "internal" : "private")} static extern void Set{_variables.Name(member)}({(setter.IsOwnerValueType ? "ref " : "")}{setter.OwnerName} target, {setter.ValueName} value);");
        if (setter.Parameters.Length > 0)
            code.Close();
    }

    private string Assign(MemberModel member, string value)
    {
        if (member.InitSetter is not { } setter)
            return $"result.{member.ClrName} = {value};";
        string holder = setter.Parameters.Length == 0 ? string.Empty : $"SetterOf{_variables.Name(member)}{setter.Arguments}.";
        return $"{holder}Set{_variables.Name(member)}({(setter.IsOwnerValueType ? "ref " : "")}result, {value});";
    }

    private bool NeedsFlag(MemberModel member) => member.IsRequired || (!_isMadeFirst && member.Read == ReadMode.Assignment);
}
