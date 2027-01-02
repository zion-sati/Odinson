using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Odinson.Generator.Model;

namespace Odinson.Generator.Analysis;

// Reads a type's list of derived types, which are its [JsonDerivedType] attributes. Without any, a closed class can have those
// that the compiler knows.
internal sealed class DerivedTypesReader(INamedTypeSymbol owner, JsonAttributes attributes, System.Func<ClosedTypes> closedTypes)
{
    public const string Settings = "JsonPolymorphic";

    private const string Attribute = "JsonDerivedType";

    private readonly HashSet<ITypeSymbol> _types = new(SymbolEqualityComparer.Default);
    private readonly HashSet<object> _names = [];
    private readonly UnlistedTypeHandling _unlisted = (UnlistedTypeHandling)attributes.Named<int>(Settings, "UnknownDerivedTypeHandling");

    // Why the list can't be used.
    public string? Problem { get; private set; }

    public static bool HasList(INamedTypeSymbol type) => HasOwnList(type) || ClosedTypes.IsAskedFor(type);

    // Whether the derived types have to be found. A list of its own takes their place.
    public static bool InfersList(INamedTypeSymbol type) => ClosedTypes.IsAskedFor(type) && !HasOwnList(type);

    private static bool HasOwnList(ITypeSymbol type) => JsonAttributes.All(type, Attribute).Any();

    // Whether the type is in the list of a base type, or has one itself.
    public static bool IsListed(INamedTypeSymbol type) => HasList(type) || Lists(type).Any();

    // The names of the members that say which type an object is, wherever the type is in a list.
    public static IEnumerable<string> MemberNames(INamedTypeSymbol type) =>
        (HasList(type) ? Lists(type).Append(type) : Lists(type)).Select(static list => MemberName(new JsonAttributes(list))).Distinct();

    // The types in the list.
    public IEnumerable<ITypeSymbol> JsonTypes => _types;

    // Null if there is no list, or a problem.
    public DerivedTypesModel? Read()
    {
        DerivedTypeModel[] types = InfersList(owner) ? Infer() : [.. JsonAttributes.All(owner, Attribute).Select(Read).OfType<DerivedTypeModel>()];
        string memberName = MemberName(attributes);
        if (types.Length == 0 && attributes.Has(Settings))
            Problem ??= "it lists none with [JsonDerivedType]";
        else if (types.Length > 0 && !UnicodeText.IsWhole(memberName))
            Problem ??= "the name of the member that says the type has half of a surrogate pair";
        return types.Length == 0 || Problem is not null
            ? null
            : new DerivedTypesModel(memberName, new EquatableArray<DerivedTypeModel>([.. types]))
            {
                Unlisted = _unlisted,
                IgnoresUnknownNames = attributes.Named<bool>(Settings, "IgnoreUnrecognizedTypeDiscriminators"),
            };
    }

    private DerivedTypeModel? Read(AttributeData attribute)
    {
        if (TypeOf(attribute) is not { } type)
            return null;
        return Read(type, attribute.ConstructorArguments.Length > 1 ? attribute.ConstructorArguments[1].Value : null);
    }

    private DerivedTypeModel[] Infer()
    {
        INamedTypeSymbol[] types = [.. closedTypes().Find(owner)];
        string[] unmarked = [.. types.Where(static type => !ValueClassifier.HasJsonAttribute(type)).Select(static type => $"'{type.Name}'")];
        Problem = !ClosedClass.Is(owner) ? "it isn't closed, so others could derive from it. Declare it closed, or list its derived types with [JsonDerivedType]"
            : types.Length == 0 ? "nothing derives from it"
            : unmarked.Length > 0 ? $"{string.Join(", ", unmarked)} {(unmarked.Length == 1 ? "has" : "have")} no [Json]"
            : types.FirstOrDefault(type => AccessOf(type) < AccessOf(owner)) is { } hidden ? $"'{hidden.Name}' is less accessible than it is"
            : null;
        return [.. types.Select(type => Read(type, type.Name))];
    }

    private DerivedTypeModel Read(ITypeSymbol type, object? name)
    {
        Problem ??= Check(type, name);
        return new DerivedTypeModel(SymbolNames.Of(type), name as string, name as int?)
        {
            IsAbstract = type.IsAbstract,
            Depth = Upward(type).Count(),
            IsOwner = SymbolEqualityComparer.Default.Equals(type, owner),
        };
    }

    private string? Check(ITypeSymbol type, object? name) =>
        !Upward(type).Contains(owner, SymbolEqualityComparer.Default) ? $"'{type.Name}' doesn't derive from it"
        : !ValueClassifier.HasJsonAttribute(type) ? $"'{type.Name}' has no [Json]"
        : type.IsAbstract && _unlisted != UnlistedTypeHandling.WriteAsNearest ? $"'{type.Name}' is abstract"
        : !_types.Add(type) ? $"'{type.Name}' is listed twice"
        : name is not null && !_names.Add(name) ? $"two of them have the name '{name}'"
        : name is string text && !UnicodeText.IsWhole(text) ? $"the name of '{type.Name}' has half of a surrogate pair"
        : null;

    // The types from the type up that have it in their list.
    private static IEnumerable<ITypeSymbol> Lists(INamedTypeSymbol type) =>
        Upward(type).Where(level => JsonAttributes.All(level, Attribute).Any(attribute => SymbolEqualityComparer.Default.Equals(TypeOf(attribute), type)) ||
            (level is INamedTypeSymbol owner && InfersList(owner) && ClosedTypes.IsFoundFor(owner, type)));

    // The least of the type and those around it. A larger number is seen by more.
    private static int AccessOf(ITypeSymbol type) => System.Math.Min(type.DeclaredAccessibility switch
    {
        Accessibility.Public => 3,
        Accessibility.Internal or Accessibility.ProtectedOrInternal => 2,
        _ => 1,
    }, type.ContainingType is { } outer ? AccessOf(outer) : int.MaxValue);

    private static ITypeSymbol? TypeOf(AttributeData attribute) =>
        attribute.ConstructorArguments.Length > 0 ? attribute.ConstructorArguments[0].Value as ITypeSymbol : null;

    private static IEnumerable<ITypeSymbol> Upward(ITypeSymbol type)
    {
        for (ITypeSymbol? level = type; level is not null; level = level.BaseType)
            yield return level;
    }

    private static string MemberName(JsonAttributes attributes) => attributes.Named<string>(Settings, "TypeDiscriminatorPropertyName") ?? "$type";
}
