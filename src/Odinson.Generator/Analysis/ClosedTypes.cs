using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Microsoft.CodeAnalysis;
using Odinson.Generator.Model;

namespace Odinson.Generator.Analysis;

// Finds the derived types of a closed class, all of which the compiler knows. One that is closed itself stands for its own
// derived types. What derives from any other is not found, as in System.Text.Json.
internal sealed class ClosedTypes(Compilation compilation, EquatableArray<DeclarationModel> declarations)
{
    private const string Switch = "InferClosedTypePolymorphism";

    private static readonly ConditionalWeakTable<Compilation, ClosedTypes> ByCompilation = new();

    private readonly HashSet<string> _aliases = [.. declarations.Where(static declaration => declaration.TypeName is null).Select(static declaration => declaration.BaseName)];

    // Without an index, for the rare type that only another one asks for.
    public static ClosedTypes Of(Compilation compilation) => ByCompilation.GetValue(compilation, static compilation => new ClosedTypes(compilation, new EquatableArray<DeclarationModel>(
        [.. compilation.SyntaxTrees.SelectMany(static tree => tree.GetRoot().DescendantNodes()).Where(DeclarationReader.IsNeeded).Select(DeclarationReader.Read)])));

    public static bool IsAskedFor(INamedTypeSymbol type) => new JsonAttributes(type).Named<bool>(DerivedTypesReader.Settings, Switch);

    // Whether the type is one of those that are found for the base.
    public static bool IsFoundFor(ITypeSymbol owner, ITypeSymbol type)
    {
        if (ClosedClass.Is(type))
            return false;
        for (ITypeSymbol? level = type.BaseType; level is not null && ClosedClass.Is(level); level = level.BaseType)
        {
            if (SymbolEqualityComparer.Default.Equals(level, owner))
                return true;
        }

        return false;
    }

    public IEnumerable<INamedTypeSymbol> Find(INamedTypeSymbol owner)
    {
        if (!SymbolEqualityComparer.Default.Equals(owner.ContainingAssembly, compilation.Assembly))
            return ClosedClass.DerivedInLibrary(owner).SelectMany(Expand);
        IEnumerable<string> names = declarations.Where(declaration => declaration.BaseName == owner.Name || _aliases.Contains(declaration.BaseName))
            .Select(static declaration => declaration.TypeName).OfType<string>().Distinct();
        return names.SelectMany(Resolve).Where(type => SymbolEqualityComparer.Default.Equals(type.BaseType, owner)).SelectMany(Expand);
    }

    private IEnumerable<INamedTypeSymbol> Expand(INamedTypeSymbol type) => ClosedClass.Is(type) ? Find(type) : [type];

    // A type that is local to its file has another name in metadata.
    private IEnumerable<INamedTypeSymbol> Resolve(string name) => compilation.Assembly.GetTypeByMetadataName(name) is { } type
        ? [type]
        : compilation.GetSymbolsWithName(name.Substring(name.LastIndexOfAny(['.', '+']) + 1), SymbolFilter.Type).OfType<INamedTypeSymbol>().Where(static type => type.IsFileLocal);
}
