using System;
using Odinson.Generator.Model;

namespace Odinson.Generator.Emission;

// Writes what the methods for collections do.
internal sealed class CollectionBodies(CodeWriter code, ValueReadEmitter reads, ValueWriteEmitter writes, Spelling spelling, StartBuffer buffer, bool ignoresCycles) : IValueBodies
{
    private const string Generic = "global::System.Collections.Generic";

    public void EmitRead(ValueModel collection)
    {
        string element = collection.Element!.TypeName;
        string value = reads.Read(collection.Element);
        if (StartBuffer.Suits(collection))
        {
            buffer.EmitRead(collection.Kind, element, value);
            return;
        }

        switch (collection.Kind)
        {
            case ValueKind.Array:
                code.Line($"var values = global::System.Array.Empty<{element}>();");
                code.Line("int count = 0;");
                code.Open("for (bool more = reader.StartArray(); more; more = reader.NextElement())");
                code.Line("if (count == values.Length)");
                code.Line("    global::System.Array.Resize(ref values, count == 0 ? 4 : count * 2);");
                code.Line($"values[count++] = {value};");
                code.Close();
                code.Line();
                code.Line("if (count != values.Length)");
                code.Line("    global::System.Array.Resize(ref values, count);");
                break;
            case ValueKind.List or ValueKind.Set:
                code.Line($"var values = new {Generic}.{(collection.Kind == ValueKind.List ? "List" : "HashSet")}<{element}>();");
                code.Line("for (bool more = reader.StartArray(); more; more = reader.NextElement())");
                code.Line($"    values.Add({value});");
                break;
            case ValueKind.Dictionary:
                code.Line($"var values = new {Generic}.Dictionary<{collection.Key!.TypeName}, {element}>();");
                code.Open("for (bool more = reader.StartObject(); more; more = reader.NextMember())");
                code.Line($"var key = {reads.ReadKey(collection.Key)};");
                code.Line($"values[key] = {value};");
                code.Close();
                code.Line();
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(collection), collection.Kind, null);
        }

        code.Line("return values;");
    }

    public void EmitWrite(ValueModel collection)
    {
        bool isDictionary = collection.Kind == ValueKind.Dictionary;
        var nesting = new NestingCalls(ignoresCycles && collection.CanHoldObjects);
        code.Line($"if (!{nesting.Start(isDictionary ? '{' : '[', "values")})");
        code.Line("    return;");
        code.Line("bool isFirst = true;");
        code.Open("foreach (var item in values)");
        code.Line("if (!isFirst)");
        code.Line("    writer.PutRaw(\",\"u8);");
        code.Line("isFirst = false;");
        if (isDictionary)
        {
            EmitKey(collection.Key!);
            writes.Write(collection.Element!, "item.Value");
        }
        else
        {
            writes.Write(collection.Element!, "item");
        }

        code.Close();
        code.Line();
        code.Line($"{nesting.End(isDictionary ? '}' : ']')};");
    }

    private void EmitKey(ValueModel key)
    {
        if (key.Kind == ValueKind.String)
        {
            code.Line($"writer.{spelling.PutString}(item.Key);");
            code.Line("writer.PutRaw(\":\"u8);");
            return;
        }

        if (key.Kind == ValueKind.EnumKey)
        {
            writes.WritePresent(key, "item.Key");
            return;
        }

        code.Line("writer.PutRaw(\"\\\"\"u8);");
        writes.WritePresent(key, "item.Key");
        code.Line("writer.PutRaw(\"\\\":\"u8);");
    }
}
