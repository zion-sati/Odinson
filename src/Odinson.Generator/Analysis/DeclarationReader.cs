using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Odinson.Generator.Model;

namespace Odinson.Generator.Analysis;

// Reads the declarations that can lead to a derived type. An editor asks at every key, so this looks at the syntax only.
internal static class DeclarationReader
{
    public static bool IsNeeded(SyntaxNode node) =>
        node is ClassDeclarationSyntax { BaseList: not null } or RecordDeclarationSyntax { BaseList: not null } or UsingDirectiveSyntax { Alias: not null };

    public static DeclarationModel Read(SyntaxNode node) => node is UsingDirectiveSyntax directive
        ? new DeclarationModel(directive.Alias!.Name.Identifier.ValueText, null)
        : new DeclarationModel(LastNameOf(((TypeDeclarationSyntax)node).BaseList!.Types[0].Type), FullNameOf((TypeDeclarationSyntax)node));

    private static string LastNameOf(TypeSyntax type) => type switch
    {
        QualifiedNameSyntax qualified => qualified.Right.Identifier.ValueText,
        AliasQualifiedNameSyntax qualified => qualified.Name.Identifier.ValueText,
        SimpleNameSyntax simple => simple.Identifier.ValueText,
        _ => string.Empty,
    };

    // As metadata has it, such as Shop.Outer+Inner`1.
    private static string FullNameOf(TypeDeclarationSyntax type)
    {
        string name = type.Identifier.ValueText + (type.TypeParameterList is { Parameters.Count: > 0 and var count } ? $"`{count}" : "");
        return type.Parent switch
        {
            TypeDeclarationSyntax outer => $"{FullNameOf(outer)}+{name}",
            BaseNamespaceDeclarationSyntax => $"{string.Join(".", type.Ancestors().OfType<BaseNamespaceDeclarationSyntax>().Reverse().SelectMany(static part => PartsOf(part.Name)))}.{name}",
            _ => name,
        };
    }

    private static IEnumerable<string> PartsOf(NameSyntax name) =>
        name.DescendantNodesAndSelf().OfType<IdentifierNameSyntax>().Select(static part => part.Identifier.ValueText);
}
