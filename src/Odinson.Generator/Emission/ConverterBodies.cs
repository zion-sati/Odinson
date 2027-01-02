using Odinson.Generator.Model;

namespace Odinson.Generator.Emission;

// Writes what the methods that call a converter do.
internal sealed class ConverterBodies(CodeWriter code) : IValueBodies
{
    public void EmitRead(ValueModel value)
    {
        code.Line("var call = reader.StartConverter();");
        code.Line($"{value.TypeName} value = default!;");
        code.Open("try");
        code.Line($"value = {value.Converter}.Read(ref reader);");
        code.Close();
        code.Open("catch (global::System.Text.Json.JsonException error) when (reader.CanLocate(error))");
        code.Line("reader.FailConverter(call, error);");
        code.Close();
        code.Line();
        code.Line("reader.EndConverter(call);");
        code.Line("return value;");
    }

    public void EmitWrite(ValueModel value)
    {
        if (value.MayBeLazy)
            code.Line("writer.KeepAll();");
        code.Line("var call = writer.StartConverter();");
        code.Line($"{value.Converter}.Write(ref writer, values);");
        code.Line("writer.EndConverter(call);");
    }
}
