using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Odinson.Generator.Analysis;

// Writes a parameter's default value as code.
internal static class DefaultValueFormatter
{
    // As an argument, which says its type, so that the call can mean no other constructor.
    public static string FormatArgument(IParameterSymbol parameter) =>
        parameter.HasExplicitDefaultValue && parameter.ExplicitDefaultValue is not null ? Format(parameter) : $"default({SymbolNames.Of(parameter.Type)})!";

    public static string Format(IParameterSymbol parameter)
    {
        if (!parameter.HasExplicitDefaultValue || parameter.ExplicitDefaultValue is not { } value)
            return "default!";

        string literal = value switch
        {
            string text => SymbolDisplay.FormatLiteral(text, quote: true),
            char character => SymbolDisplay.FormatLiteral(character, quote: true),
            bool isTrue => isTrue ? "true" : "false",
            double.NaN => "double.NaN",
            double.PositiveInfinity => "double.PositiveInfinity",
            double.NegativeInfinity => "double.NegativeInfinity",
            double number => $"{number.ToString("R", CultureInfo.InvariantCulture)}d",
            float.NaN => "float.NaN",
            float.PositiveInfinity => "float.PositiveInfinity",
            float.NegativeInfinity => "float.NegativeInfinity",
            float number => $"{number.ToString("R", CultureInfo.InvariantCulture)}f",
            decimal number => $"{number.ToString(CultureInfo.InvariantCulture)}m",
            _ => string.Format(CultureInfo.InvariantCulture, "{0}", value),
        };
        return parameter.Type.SpecialType is SpecialType.System_String or SpecialType.System_Char or SpecialType.System_Boolean
            ? literal
            : $"({SymbolNames.Of(parameter.Type)})({literal})";
    }
}
