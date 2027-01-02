using System;
using Odinson.Generator.Model;

namespace Odinson.Generator.Emission;

// Writes what the methods for collections do.
internal sealed class CollectionBodies(CodeWriter code, ValueMethods methods, ValueReadEmitter reads, ValueWriteEmitter writes, Spelling spelling, StartBuffer buffer, bool ignoresCycles) : IValueBodies
{
    private const string Generic = "global::System.Collections.Generic";
    private const string Documents = "global::Odinson.Documents";

    public void EmitRead(ValueModel collection)
    {
        string element = collection.Element!.TypeName;
        string value = reads.Read(collection.Element);
        string made = MadeTypeOf(collection);
        string isEmpty = collection.Kind == ValueKind.Dictionary ? "!reader.StartObject()" : "!reader.StartArray()";
        code.Line($"if ({isEmpty})");
        code.Line($"    return reader.GetLarge<{made}>() ?? {(collection.Kind == ValueKind.Array ? $"global::System.Array.Empty<{element}>()" : $"new {made}()")};");
        if (StartBuffer.Suits(collection))
        {
            buffer.EmitRead(collection.Kind, element, value);
            return;
        }

        // A piece of a large one adds to what is there. A set or dictionary of its own would soon be garbage, and so large that it
        // costs a full collection now and then.
        string started = $"var values = reader.GetLarge<{made}>() ?? new {made}();";
        switch (collection.Kind)
        {
            case ValueKind.Array:
                code.Line($"var values = global::System.Array.Empty<{element}>();");
                code.Line("int count = 0;");
                code.Open("do");
                code.Line("if (count == values.Length)");
                code.Line("    global::System.Array.Resize(ref values, count == 0 ? 4 : count * 2);");
                code.Line($"values[count++] = {value};");
                code.Close();
                code.Line("while (reader.NextElement());");
                code.Line();
                code.Line("if (count != values.Length)");
                code.Line("    global::System.Array.Resize(ref values, count);");
                break;
            case ValueKind.List or ValueKind.Set:
                code.Line(collection.Kind == ValueKind.Set ? started : $"var values = new {made}();");
                code.Line("do");
                code.Line($"    values.Add({value});");
                code.Line("while (reader.NextElement());");
                break;
            case ValueKind.Dictionary:
                code.Line(started);
                code.Open("do");
                code.Line($"var key = {reads.ReadKey(collection.Key!)};");
                code.Line($"values[key] = {value};");
                code.Close();
                code.Line("while (reader.NextMember());");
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
        bool watchesCycles = ignoresCycles && collection.CanHoldObjects;
        var nesting = new NestingCalls(watchesCycles);
        if (collection.MayBeLazy)
        {
            code.Line($"if (values is not {Generic}.ICollection<{collection.Element!.TypeName}>)");
            code.Line("    writer.KeepAll();");
        }

        if (watchesCycles)
        {
            code.Line($"if (!{nesting.Start(isDictionary ? '{' : '[', "values")})");
            code.Line("    return;");
        }
        else
        {
            code.Open($"if (!writer.PutCollectionStart((byte)'{(isDictionary ? '{' : '[')}'))");
            EmitParts(collection);
            code.Line("return;");
            code.Close();
            code.Line();
        }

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

    // Of a large document, for the one who sends it. Each part is a small collection that this same method writes.
    private void EmitParts(ValueModel collection)
    {
        string elements = collection.Kind == ValueKind.Dictionary ? $"{collection.Key!.TypeName}, {collection.Element!.TypeName}" : collection.Element!.TypeName;
        code.Line($"writer.Put{collection.Kind}Later<{elements}, {PartsOf(collection)}>(values);");
    }

    // Names the method for writing as a type.
    public void EmitPartWriter(ValueModel collection)
    {
        if (ignoresCycles && collection.CanHoldObjects)
            return;
        string name = methods.NameOf(collection);
        code.Line();
        code.Open($"private readonly struct {PartsOf(collection)} : {Documents}.IJsonPartWriter<{MadeTypeOf(collection)}>");
        code.Line($"public static void Write(ref global::Odinson.JsonWriter writer, {MadeTypeOf(collection)} values) => Write{name}(ref writer, values);");
        code.Close();
    }

    private string PartsOf(ValueModel collection) => $"PartsOf{methods.NameOf(collection)}";

    // What a method for reading makes, whatever the member's type is.
    private static string MadeTypeOf(ValueModel collection) => collection.Kind switch
    {
        ValueKind.Array => $"{collection.Element!.TypeName}[]",
        ValueKind.Dictionary => $"{Generic}.Dictionary<{collection.Key!.TypeName}, {collection.Element!.TypeName}>",
        _ => $"{Generic}.{(collection.Kind == ValueKind.List ? "List" : "HashSet")}<{collection.Element!.TypeName}>",
    };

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
