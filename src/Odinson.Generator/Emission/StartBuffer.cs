using Odinson.Generator.Model;

namespace Odinson.Generator.Emission;

// Reads arrays and lists into a small buffer on the stack first. Most are short and end in it, and then get exactly the memory
// they need. Growing from a few elements would leave a piece of memory behind at each step. The elements leave the buffer one by
// one. The runtime's copy of references, behind ToArray and AddRange, uses older vector instructions than the code that clears the
// buffer, and newer Intel processors wait more than a hundred cycles each time one follows the other.
internal sealed class StartBuffer(CodeWriter code)
{
    private const int Length = 16;

    private const string Name = "JsonStartBuffer";

    private bool _isUsed;

    // Lists can be inside each other, so large structs stay off the stack.
    public static bool Suits(ValueModel collection) => collection is { Kind: ValueKind.Array or ValueKind.List, HasSmallElements: true };

    public void EmitRead(ValueKind kind, string element, string value)
    {
        _isUsed = true;
        bool isList = kind == ValueKind.List;
        string list = $"global::System.Collections.Generic.List<{element}>";
        code.Line("if (!reader.StartArray())");
        code.Line($"    return {(isList ? $"new {list}()" : $"global::System.Array.Empty<{element}>()")};");
        code.Line($"var start = new {Name}<{element}>();");
        code.Line("int count = 0;");
        code.Line("bool more = true;");
        code.Line($"for (; more && count < {Length}; more = reader.NextElement())");
        code.Line($"    start[count++] = {value};");
        if (isList)
            EmitList(list, element, value);
        else
            EmitArray(element, value);
    }

    // The buffer's type, if something uses it.
    public void EmitType()
    {
        if (!_isUsed)
            return;
        code.Line();
        code.Line($"[global::System.Runtime.CompilerServices.InlineArray({Length})]");
        code.Open($"private struct {Name}<TElement>");
        code.Line("private TElement _first;");
        code.Close();
    }

    private void EmitList(string list, string element, string value)
    {
        code.Line($"var values = new {list}(more ? {2 * Length} : count);");
        code.Line("for (int i = 0; i < count; i++)");
        code.Line("    values.Add(start[i]);");
        code.Line("for (; more; more = reader.NextElement())");
        code.Line($"    values.Add({value});");
        code.Line("return values;");
    }

    private void EmitArray(string element, string value)
    {
        code.Line($"var values = global::System.GC.AllocateUninitializedArray<{element}>(count);");
        code.Line("for (int i = 0; i < count; i++)");
        code.Line("    values[i] = start[i];");
        code.Line("if (!more)");
        code.Line("    return values;");
        code.Line();
        code.Open("for (; more; more = reader.NextElement())");
        code.Line("if (count == values.Length)");
        code.Line("    global::System.Array.Resize(ref values, count * 2);");
        code.Line($"values[count++] = {value};");
        code.Close();
        code.Line();
        code.Line("if (count != values.Length)");
        code.Line("    global::System.Array.Resize(ref values, count);");
        code.Line("return values;");
    }
}
