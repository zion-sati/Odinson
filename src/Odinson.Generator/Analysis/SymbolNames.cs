using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Odinson.Generator.Analysis;

// How generated code names a symbol.
internal static class SymbolNames
{
    private static readonly SymbolDisplayFormat Format = SymbolDisplayFormat.FullyQualifiedFormat
        .AddMiscellaneousOptions(SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

    // The type itself without the annotation "?", its arguments with theirs.
    public static string Of(ITypeSymbol type) =>
        (type.IsValueType ? type : type.WithNullableAnnotation(NullableAnnotation.NotAnnotated)).ToDisplayString(Format);

    // The same, with renamed type parameters substituted by symbol identity.
    public static string Of(ITypeSymbol type, IReadOnlyDictionary<ITypeParameterSymbol, string> typeParameters)
    {
        ITypeSymbol normalized = type.IsValueType ? type : type.WithNullableAnnotation(NullableAnnotation.NotAnnotated);
        return typeParameters.Count == 0
            ? normalized.ToDisplayString(Format)
            : string.Concat(normalized.ToDisplayParts(Format).Select(part =>
                part.Kind == SymbolDisplayPartKind.TypeParameterName && part.Symbol is ITypeParameterSymbol parameter && typeParameters.TryGetValue(parameter, out string? name)
                    ? name
                    : part.ToString()));
    }

    // The full name in the assembly, such as Shop.Outer+Inner`1.
    public static string InMetadata(INamespaceOrTypeSymbol symbol) => symbol switch
    {
        { ContainingType: { } outer } => $"{InMetadata(outer)}+{symbol.MetadataName}",
        { ContainingNamespace: { IsGlobalNamespace: false } space } => $"{InMetadata(space)}.{symbol.MetadataName}",
        _ => symbol.MetadataName,
    };

    public static string Escape(string name) =>
        SyntaxFacts.GetKeywordKind(name) != SyntaxKind.None || SyntaxFacts.GetContextualKeywordKind(name) != SyntaxKind.None ? $"@{name}" : name;
}
