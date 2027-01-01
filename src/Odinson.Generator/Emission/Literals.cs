using Microsoft.CodeAnalysis.CSharp;

namespace Odinson.Generator.Emission;

// JSON text as C# literals of UTF-8 bytes.
internal static class Literals
{
    public static string Utf8(string text) => $"{SymbolDisplay.FormatLiteral(text, quote: true)}u8";
}
