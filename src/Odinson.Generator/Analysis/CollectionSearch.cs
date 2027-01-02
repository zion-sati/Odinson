using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Microsoft.CodeAnalysis;

namespace Odinson.Generator.Analysis;

// Says whether a collection can be in an object of a type, also further down. Without one the object can't get large, apart from
// its strings, and needs no code to be read or written in pieces. A member that is not in the JSON counts too, which only
// costs that code.
internal sealed class CollectionSearch
{
    private static readonly ConditionalWeakTable<TypeList, CollectionSearch> ByList = new();

    private readonly TypeList _list;
    private readonly Dictionary<ITypeSymbol, bool> _known = new(SymbolEqualityComparer.Default);

    private CollectionSearch(TypeList list) => _list = list;

    public static CollectionSearch Of(TypeList list) => ByList.GetValue(list, static list => new CollectionSearch(list));

    public bool FindsIn(ITypeSymbol type)
    {
        lock (_known)
        {
            if (_known.TryGetValue(type, out bool known))
                return known;
            var seen = new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default);
            bool isFound = Search(type, seen);
            // Without a collection there is none in any of the types that were seen on the way.
            foreach (ITypeSymbol without in isFound ? [] : seen)
                _known[without] = false;
            return isFound;
        }
    }

    private bool Search(ITypeSymbol type, HashSet<ITypeSymbol> seen)
    {
        if (_known.TryGetValue(type, out bool known))
            return known;
        if (!seen.Add(type))
            return false;
        bool isFound = MemberTypes(type).Any(member => IsCollection(member) || (IsJson(member) && Search(member, seen)));
        if (isFound)
            _known[type] = true;
        return isFound;
    }

    private bool IsJson(ITypeSymbol type) => ValueClassifier.HasJsonAttribute(type) || _list.Contains(type);

    private static bool IsCollection(ITypeSymbol type) =>
        type is IArrayTypeSymbol { ElementType.SpecialType: not SpecialType.System_Byte } || (type is INamedTypeSymbol named && ValueClassifier.IsKnownCollection(named));

    private static IEnumerable<ITypeSymbol> MemberTypes(ITypeSymbol type)
    {
        for (ITypeSymbol? level = type; level is not null; level = level.BaseType)
        {
            foreach (ISymbol member in level.GetMembers().Where(static member => !member.IsStatic))
            {
                if (TypeOf(member) is { } found)
                    yield return found is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable ? nullable.TypeArguments[0] : found;
            }
        }
    }

    private static ITypeSymbol? TypeOf(ISymbol member) => member switch
    {
        IPropertySymbol property => property.Type,
        IFieldSymbol field => field.Type,
        _ => null,
    };
}
