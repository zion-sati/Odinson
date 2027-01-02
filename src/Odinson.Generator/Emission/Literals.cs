using Microsoft.CodeAnalysis.CSharp;

namespace Odinson.Generator.Emission;

// JSON text as C# literals.
internal static class Literals
{
    public static string Utf8(string text) => $"{SymbolDisplay.FormatLiteral(text, quote: true)}u8";

    public static string Text(string text) => SymbolDisplay.FormatLiteral(text, quote: true);
}
