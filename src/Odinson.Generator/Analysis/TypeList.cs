using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Microsoft.CodeAnalysis;

namespace Odinson.Generator.Analysis;

// The types that an assembly lists with [assembly: Json(typeof(...))], each with the class that its methods are in.
internal sealed class TypeList
{
    private static readonly ConditionalWeakTable<Compilation, TypeList> ByCompilation = new();
    private static readonly ConditionalWeakTable<IAssemblySymbol, TypeList> ByAssembly = new();

    private readonly Dictionary<ITypeSymbol, (AttributeData Attribute, string ClassName)> _types = new(SymbolEqualityComparer.Default);

    private TypeList(IAssemblySymbol assembly, Compilation? compilation)
    {
        var taken = new HashSet<string>();
        foreach (AttributeData attribute in assembly.GetAttributes())
        {
            if (!IsJsonAttribute(attribute) || TypeOf(attribute) is not { } type || _types.ContainsKey(type))
                continue;
            string name = ReadableName(type);
            string className = $"{name}Json";
            for (int number = 2; !taken.Add(className) || IsTaken(compilation, assembly, className); number++)
                className = $"{name}Json{number}";
            _types.Add(type, (attribute, className));
        }
    }

    public static TypeList Of(Compilation compilation) => ByCompilation.GetValue(compilation, static compilation => new TypeList(compilation.Assembly, compilation));

    public static TypeList Of(IAssemblySymbol assembly) => ByAssembly.GetValue(assembly, static assembly => new TypeList(assembly, null));

    public static bool IsJsonAttribute(AttributeData attribute) => attribute.AttributeClass?.ToDisplayString() == WellKnownNames.JsonAttribute;

    // Null if the attribute names none.
    public static ITypeSymbol? TypeOf(AttributeData attribute) =>
        attribute.ConstructorArguments.Length == 1 ? attribute.ConstructorArguments[0].Value as ITypeSymbol : null;

    public bool Contains(ITypeSymbol type) => _types.ContainsKey(type);

    // Of the first one if the type is listed twice.
    public AttributeData AttributeOf(ITypeSymbol type) => _types[type].Attribute;

    // Null for a type that is not listed.
    public string? ClassNameOf(ITypeSymbol type) => _types.TryGetValue(type, out (AttributeData, string ClassName) listed) ? listed.ClassName : null;

    // Such as PageOfOrder.
    private static string ReadableName(ITypeSymbol type) => type switch
    {
        IArrayTypeSymbol array => $"ArrayOf{ReadableName(array.ElementType)}",
        INamedTypeSymbol { ContainingType: { } outer } named => ReadableName(outer) + WithArguments(named),
        INamedTypeSymbol named => WithArguments(named),
        _ => type.Name,
    };

    private static string WithArguments(INamedTypeSymbol type) =>
        type.TypeArguments.IsEmpty ? type.Name : $"{type.Name}Of{string.Join("And", type.TypeArguments.Select(ReadableName))}";

    // A global namespace or non-generic type of the same name would collide with the generated class or warn on global:: lookups.
    private static bool IsTaken(Compilation? compilation, IAssemblySymbol assembly, string name) =>
        compilation is null
            ? assembly.GlobalNamespace.GetMembers(name).Any(IsConflict)
            : compilation.GlobalNamespace.GetMembers(name).Any(member =>
                IsConflict(member) && (member is INamespaceSymbol || SymbolEqualityComparer.Default.Equals(member.ContainingAssembly, assembly) || compilation.IsSymbolAccessibleWithin(member, assembly)));

    private static bool IsConflict(ISymbol member) => member is INamespaceSymbol or INamedTypeSymbol { Arity: 0 };
}
