using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Odinson.Generator.Model;

namespace Odinson.Generator.Analysis;

// Says how a type stands in JSON, or that Odinson does not support it.
internal sealed class ValueClassifier(ConverterReader converters, TypeList list, bool namesEnums)
{
    private static readonly Dictionary<SpecialType, ValueKind> SpecialTypes = new()
    {
        [SpecialType.System_Boolean] = ValueKind.Boolean,
        [SpecialType.System_SByte] = ValueKind.SByte,
        [SpecialType.System_Int16] = ValueKind.Int16,
        [SpecialType.System_Int32] = ValueKind.Int32,
        [SpecialType.System_Int64] = ValueKind.Int64,
        [SpecialType.System_Byte] = ValueKind.Byte,
        [SpecialType.System_UInt16] = ValueKind.UInt16,
        [SpecialType.System_UInt32] = ValueKind.UInt32,
        [SpecialType.System_UInt64] = ValueKind.UInt64,
        [SpecialType.System_Single] = ValueKind.Single,
        [SpecialType.System_Double] = ValueKind.Double,
        [SpecialType.System_Decimal] = ValueKind.Decimal,
        [SpecialType.System_String] = ValueKind.String,
        [SpecialType.System_Char] = ValueKind.Char,
        [SpecialType.System_DateTime] = ValueKind.DateTime,
    };

    private static readonly Dictionary<string, ValueKind> SystemTypes = new()
    {
        ["Guid"] = ValueKind.Guid,
        ["DateTimeOffset"] = ValueKind.DateTimeOffset,
        ["DateOnly"] = ValueKind.DateOnly,
        ["TimeOnly"] = ValueKind.TimeOnly,
        ["TimeSpan"] = ValueKind.TimeSpan,
        ["Uri"] = ValueKind.Uri,
        ["Version"] = ValueKind.Version,
    };

    private static readonly Dictionary<string, ValueKind> Collections = new()
    {
        ["List`1"] = ValueKind.List,
        ["IList`1"] = ValueKind.List,
        ["ICollection`1"] = ValueKind.List,
        ["IEnumerable`1"] = ValueKind.List,
        ["IReadOnlyList`1"] = ValueKind.List,
        ["IReadOnlyCollection`1"] = ValueKind.List,
        ["HashSet`1"] = ValueKind.Set,
        ["ISet`1"] = ValueKind.Set,
        ["IReadOnlySet`1"] = ValueKind.Set,
        ["Dictionary`2"] = ValueKind.Dictionary,
        ["IDictionary`2"] = ValueKind.Dictionary,
        ["IReadOnlyDictionary`2"] = ValueKind.Dictionary,
    };

    private readonly HashSet<ITypeSymbol> _jsonTypes = new(SymbolEqualityComparer.Default);
    private readonly HashSet<ITypeSymbol> _listedTypes = new(SymbolEqualityComparer.Default);

    // The types with [Json] in all that was classified.
    public IEnumerable<ITypeSymbol> JsonTypes => _jsonTypes.Concat(_listedTypes);

    // What a member's type failed on: itself, or what a collection in it holds.
    public ITypeSymbol? Unsupported { get; private set; }

    // A member's own attributes come before those of its type. Null if the type or its converter is not supported.
    public ValueModel? Classify(ITypeSymbol type, JsonAttributes attributes) =>
        attributes.Argument<ITypeSymbol>("JsonConverter") is { } converter ? converters.Read(converter, type) : Classify(type);

    private ValueModel? Classify(ITypeSymbol type)
    {
        ValueModel? value = Find(type);
        if (value is null)
            Unsupported ??= type;
        return value;
    }

    private ValueModel? Find(ITypeSymbol type)
    {
        if (SpecialTypes.TryGetValue(type.SpecialType, out ValueKind special))
            return Create(special, type);
        if (type is IArrayTypeSymbol { IsSZArray: true } array)
            return array.ElementType.SpecialType == SpecialType.System_Byte ? Create(ValueKind.Bytes, type) : WithElement(ValueKind.Array, type, array.ElementType);
        if (type is not INamedTypeSymbol named)
            return null;
        if (named.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T)
            return WithElement(ValueKind.Nullable, type, named.TypeArguments[0]) is { } nullable ? nullable with { CanBeNull = true } : null;
        // As in System.Text.Json, the setting comes before what the enum itself says.
        if (namesEnums && named.TypeKind == TypeKind.Enum)
            return converters.ReadEnum("JsonStringEnumConverter", named);
        if (new JsonAttributes(named).Argument<ITypeSymbol>("JsonConverter") is { } converter)
            return converters.Read(converter, type);
        if (HasJsonAttribute(named))
            _jsonTypes.Add(named);
        if (_jsonTypes.Contains(named) || named.ToDisplayString() == WellKnownNames.Value)
            return CreateJson(named, null);
        if (named.TypeKind == TypeKind.Enum)
            return new JsonAttributes(named).Unsupported.Any() ? null : WithElement(ValueKind.Enum, type, named.EnumUnderlyingType!);

        string space = named.ContainingNamespace?.ToDisplayString() ?? string.Empty;
        if (space == "System" && SystemTypes.TryGetValue(named.Name, out ValueKind system) && !named.IsGenericType)
            return Create(system, type);
        if (IsKnownCollection(named))
            return Collections[named.MetadataName] is var collection and not ValueKind.Dictionary ? WithElement(collection, type, named.TypeArguments[0]) : CreateDictionary(named);
        if (list.ClassNameOf(named) is not { } extensions)
            return null;
        _listedTypes.Add(named);
        return CreateJson(named, extensions);
    }

    private ValueModel CreateJson(INamedTypeSymbol type, string? extensions) =>
        Create(ValueKind.JsonType, type) with { CanHoldObjects = type.ToDisplayString() != WellKnownNames.Value, CanHoldCollections = CollectionSearch.Of(list).FindsIn(type), Extensions = extensions };

    // One of .NET's that members can have. A list of types may name it too, which makes no difference for members: what they
    // say about its elements still counts.
    public static bool IsKnownCollection(INamedTypeSymbol type) =>
        Collections.ContainsKey(type.MetadataName) && type.ContainingNamespace?.ToDisplayString() == "System.Collections.Generic";

    public static bool HasJsonAttribute(ITypeSymbol type) =>
        type.GetAttributes().Any(TypeList.IsJsonAttribute);

    // System.Text.Json writes such a type as an array or a dictionary, whatever other members it has.
    public static bool IsCollection(ITypeSymbol type) => type.AllInterfaces.Any(static contract => contract.SpecialType == SpecialType.System_Collections_IEnumerable);

    private ValueModel? CreateDictionary(INamedTypeSymbol type)
    {
        ValueModel? key = ClassifyKey(type.TypeArguments[0]);
        if (key is null || key.Kind is not (ValueKind.EnumKey or ValueKind.String or (>= ValueKind.SByte and <= ValueKind.UInt64)))
        {
            // Nothing that can be done to the key's type makes it a name.
            Unsupported = type;
            return null;
        }

        return WithElement(ValueKind.Dictionary, type, type.TypeArguments[1]) is { } dictionary
            ? dictionary with { Key = key, ReadableName = $"DictionaryOf{key.ReadableName}To{dictionary.Element!.ReadableName}" }
            : null;
    }

    // A key is a name, so an enum is one by its names whatever attribute it has.
    private ValueModel? ClassifyKey(ITypeSymbol type)
    {
        ValueModel? value = Classify(type);
        if (value is not { Kind: ValueKind.Enum or ValueKind.NamedEnum })
            return value;
        return EnumReader.Read((INamedTypeSymbol)type, out _) is { } names
            ? new ValueModel(ValueKind.EnumKey, value.TypeName, $"{value.ReadableName}Key", CanBeNull: false) { Names = names }
            : null;
    }

    private ValueModel? WithElement(ValueKind kind, ITypeSymbol type, ITypeSymbol elementType)
    {
        if (Classify(elementType) is not { } element)
            return null;
        string readable = kind switch
        {
            ValueKind.Array => $"ArrayOf{element.ReadableName}",
            ValueKind.List => $"ListOf{element.ReadableName}",
            ValueKind.Set => $"SetOf{element.ReadableName}",
            ValueKind.Nullable => $"Nullable{element.ReadableName}",
            _ => type.Name,
        };
        return Create(kind, type) with { Element = element, ReadableName = readable, CanHoldObjects = element.CanHoldObjects, MayBeLazy = type.SpecialType == SpecialType.None && type.MetadataName == "IEnumerable`1", HasSmallElements = StructSize.IsSmall(elementType) };
    }

    private static ValueModel Create(ValueKind kind, ITypeSymbol type) =>
        new(kind, SymbolNames.Of(type), type.Name, CanBeNull: !type.IsValueType);
}
