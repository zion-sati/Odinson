using System;
using Odinson.Generator.Model;

namespace Odinson.Generator.Emission;

// The statements that write a value.
internal sealed class ValueWriteEmitter(CodeWriter code, ValueMethods methods, Spelling spelling)
{
    private const string Formats = "global::Odinson.Formats.JsonFormat";
    private const string Null = "writer.PutRaw(\"null\"u8);";

    // Evaluates the expression once.
    public void Write(ValueModel value, string expression)
    {
        if (value.Kind == ValueKind.String)
        {
            code.Line($"writer.{spelling.PutStringOrNull}({expression});");
            return;
        }

        if (!value.CanBeNull)
        {
            WritePresent(value, expression);
            return;
        }

        code.Line($"if ({expression} is {{ }} present)");
        code.Indent();
        WritePresent(value, "present");
        code.Unindent();
        code.Line("else");
        code.Indent();
        code.Line(Null);
        code.Unindent();
    }

    public void WritePresent(ValueModel value, string expression) => code.Line(NumberCalls.Write(value, expression) ?? value.Kind switch
    {
        ValueKind.Boolean => $"writer.PutBoolean({expression});",
        ValueKind.SByte or ValueKind.Int16 or ValueKind.Int32 or ValueKind.Int64 => $"writer.PutSigned({expression});",
        ValueKind.Byte or ValueKind.UInt16 or ValueKind.UInt32 or ValueKind.UInt64 => $"writer.PutUnsigned({expression});",
        ValueKind.Single => $"writer.PutSingle({expression});",
        ValueKind.Double => $"writer.PutDouble({expression});",
        ValueKind.Decimal => $"writer.PutDecimal({expression});",
        ValueKind.String => $"writer.{spelling.PutString}({expression});",
        ValueKind.Enum => $"writer.{(value.Element!.Kind <= ValueKind.Int64 ? "PutSigned" : "PutUnsigned")}(({value.Element.TypeName}){expression});",
        ValueKind.JsonType when value.Extensions is not null => $"global::{value.Extensions}.WriteJson({expression}, ref writer);",
        ValueKind.JsonType => $"{expression}.WriteJson(ref writer);",
        ValueKind.Array or ValueKind.List or ValueKind.Set or ValueKind.Dictionary or ValueKind.Converted or ValueKind.NamedEnum or ValueKind.EnumKey => $"Write{methods.NameOf(value)}(ref writer, {expression});",
        ValueKind.Char => spelling.PutChar(expression),
        ValueKind.Guid or ValueKind.DateTime or ValueKind.DateTimeOffset or ValueKind.DateOnly or ValueKind.TimeOnly or
            ValueKind.TimeSpan or ValueKind.Bytes => $"{Formats}.Put{value.Kind}(ref writer, {expression});",
        ValueKind.Uri => $"writer.{spelling.PutString}({expression}.OriginalString);",
        ValueKind.Version => $"writer.{spelling.PutString}({expression}.ToString());",
        ValueKind.Nullable => PresentOf(value.Element!, expression),
        _ => throw new ArgumentOutOfRangeException(nameof(value), value.Kind, null),
    });

    // The pattern has already taken the value out of the nullable type, so only its kind matters.
    private string PresentOf(ValueModel element, string expression)
    {
        var inner = new CodeWriter();
        new ValueWriteEmitter(inner, methods, spelling).WritePresent(element, expression);
        return inner.ToString().Trim();
    }
}
