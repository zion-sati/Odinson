using Odinson.Generator.Model;

namespace Odinson.Generator.Emission;

// Writes the methods for collections, converters and enums by name.
internal sealed class ValueMethodEmitter(CodeWriter code, ValueMethods methods, CollectionBodies collections, IValueBodies converters, IValueBodies enums, IValueBodies enumKeys)
{
    public void Emit()
    {
        for (int i = 0; i < methods.Count; i++)
        {
            (ValueModel value, string name) = methods[i];
            IValueBodies bodies = value.Kind switch
            {
                ValueKind.Converted => converters,
                ValueKind.NamedEnum => enums,
                ValueKind.EnumKey => enumKeys,
                _ => collections,
            };
            code.Line();
            code.Open($"private static {value.TypeName} Read{name}(ref global::Odinson.JsonReader reader)");
            bodies.EmitRead(value);
            code.Close();
            code.Line();
            code.Open($"private static void Write{name}(ref global::Odinson.JsonWriter writer, {value.TypeName} values)");
            bodies.EmitWrite(value);
            code.Close();
            if (bodies == collections)
                collections.EmitPartWriter(value);
        }
    }
}
