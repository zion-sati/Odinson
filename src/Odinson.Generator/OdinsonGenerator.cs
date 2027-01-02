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
            static (match, cancellation) => match.TargetSymbol is INamedTypeSymbol type && !IsReadApart(type)
                ? new TypeReader(match.SemanticModel.Compilation, cancellation).Read(type)
                : null)
            .Where(static result => result is not null)
            .Select(static (result, _) => result!)
            .WithTrackingName("Types");

        IncrementalValuesProvider<GenerationResult> closed = ReadClosedTypes(context).WithTrackingName("Closed");

        IncrementalValuesProvider<GenerationResult> listed = context.SyntaxProvider.ForAttributeWithMetadataName(
            WellKnownNames.JsonAttribute,
            static (node, _) => node is CompilationUnitSyntax,
            static (match, cancellation) => new EquatableArray<GenerationResult>(
                [.. match.Attributes.Select(attribute => new TypeReader(match.SemanticModel.Compilation, cancellation, attribute).ReadEntry())]))
            .SelectMany(static (results, _) => results)
            .WithTrackingName("Listed");

        context.RegisterSourceOutput(results, Write);
        context.RegisterSourceOutput(closed, Write);
        context.RegisterSourceOutput(listed, Write);
        context.RegisterSourceOutput(listed.Where(static result => result.Type is not null).Collect().Select(static (all, _) => all.Length > 0), static (output, isNeeded) =>
        {
            if (isNeeded)
                output.AddSource("Microsoft.CodeAnalysis.EmbeddedAttribute.g.cs", ExtensionEmitter.EmbeddedAttribute);
        });
    }

    // Which types derive from a closed class can change with any file. So these few types are read apart, with an index of the
    // project's declarations that an edit elsewhere leaves as it is.
    private static IncrementalValuesProvider<GenerationResult> ReadClosedTypes(IncrementalGeneratorInitializationContext context)
    {
        IncrementalValuesProvider<string> names = context.SyntaxProvider.ForAttributeWithMetadataName(
            WellKnownNames.PolymorphicAttribute,
            static (node, _) => node is TypeDeclarationSyntax and not InterfaceDeclarationSyntax,
            static (match, _) => match.TargetSymbol is INamedTypeSymbol type && ValueClassifier.HasJsonAttribute(type) && IsReadApart(type) ? SymbolNames.InMetadata(type) : null)
            .Where(static name => name is not null)
            .Select(static (name, _) => name!);
        IncrementalValueProvider<EquatableArray<DeclarationModel>> declarations = context.SyntaxProvider.CreateSyntaxProvider(
            static (node, _) => DeclarationReader.IsNeeded(node),
            static (match, _) => DeclarationReader.Read(match.Node))
            .Collect()
            .Select(static (all, _) => new EquatableArray<DeclarationModel>([.. all]));
        return names.Combine(declarations).Combine(context.CompilationProvider).Select(static (source, cancellation) =>
        {
            ((string name, EquatableArray<DeclarationModel> all), Compilation compilation) = source;
            return new TypeReader(compilation, cancellation, closedTypes: new ClosedTypes(compilation, all)).Read(compilation.Assembly.GetTypeByMetadataName(name)!);
        });
    }

    // One that is local to its file has no name by which it could be found again, and is an error anyway.
    private static bool IsReadApart(INamedTypeSymbol type) => DerivedTypesReader.InfersList(type) && !type.IsFileLocal;

    private static void Write(SourceProductionContext output, GenerationResult result)
    {
        foreach (DiagnosticModel diagnostic in result.Diagnostics)
            output.ReportDiagnostic(diagnostic.ToDiagnostic());
        if (result.Type is { } type)
            output.AddSource(type.FileName, TypeEmitter.Emit(type));
    }
}
