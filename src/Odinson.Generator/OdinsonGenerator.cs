using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Odinson.Generator.Analysis;
using Odinson.Generator.Emission;
using Odinson.Generator.Model;

namespace Odinson.Generator;

/// <summary>Writes the JSON reader and writer of each type with [Json], and of each type in an assembly's list.</summary>
[Generator(LanguageNames.CSharp)]
public sealed class OdinsonGenerator : IIncrementalGenerator
{
    /// <inheritdoc/>
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        IncrementalValuesProvider<GenerationResult> results = context.SyntaxProvider.ForAttributeWithMetadataName(
            WellKnownNames.JsonAttribute,
            static (node, _) => node is TypeDeclarationSyntax and not InterfaceDeclarationSyntax,
            static (match, cancellation) => new TypeReader(match.SemanticModel.Compilation, cancellation).Read((INamedTypeSymbol)match.TargetSymbol))
            .WithTrackingName("Types");

        IncrementalValuesProvider<GenerationResult> listed = context.SyntaxProvider.ForAttributeWithMetadataName(
            WellKnownNames.JsonAttribute,
            static (node, _) => node is CompilationUnitSyntax,
            static (match, cancellation) => new EquatableArray<GenerationResult>(
                [.. match.Attributes.Select(attribute => new TypeReader(match.SemanticModel.Compilation, cancellation, attribute).ReadEntry())]))
            .SelectMany(static (results, _) => results)
            .WithTrackingName("Listed");

        context.RegisterSourceOutput(results, Write);
        context.RegisterSourceOutput(listed, Write);
        context.RegisterSourceOutput(listed.Where(static result => result.Type is not null).Collect().Select(static (all, _) => all.Length > 0), static (output, isNeeded) =>
        {
            if (isNeeded)
                output.AddSource("Microsoft.CodeAnalysis.EmbeddedAttribute.g.cs", ExtensionEmitter.EmbeddedAttribute);
        });
    }

    private static void Write(SourceProductionContext output, GenerationResult result)
    {
        foreach (DiagnosticModel diagnostic in result.Diagnostics)
            output.ReportDiagnostic(diagnostic.ToDiagnostic());
        if (result.Type is { } type)
            output.AddSource(type.FileName, TypeEmitter.Emit(type));
    }
}
