using System.Linq;
using Microsoft.CodeAnalysis;
using Odinson.Generator.Model;

namespace Odinson.Generator.Analysis;

// Reads what [JsonConverter] says about a value of a given type, for code inside another type or beside it in the assembly.
internal sealed class ConverterReader(Compilation compilation, ISymbol user)
{
    // The last converter that can't be used, and why.
    public (string Converter, string Reason)? Problem { get; private set; }

    // The value as the converter reads and writes it. Null if the converter can't be used.
    public ValueModel? Read(ITypeSymbol converter, ITypeSymbol type)
    {
        if (IsForEnumNames(converter))
            return ReadNullableEnum(converter, type);
        if (Accepts(converter, type))
            return Create(converter, type);

        // A converter for a value type also serves the nullable one. It never sees null then.
        if (type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable && Accepts(converter, nullable.TypeArguments[0]))
        {
            return NullableOf(Create(converter, nullable.TypeArguments[0]), type);
        }

        string shown = type.WithNullableAnnotation(NullableAnnotation.NotAnnotated).ToDisplayString();
        Problem = (converter.Name, IsOfSystemTextJson(converter)
            ? "it derives from System.Text.Json's JsonConverter, and Odinson calls static methods"
            : $"it needs accessible methods 'static {shown} Read(ref JsonReader reader)' and 'static void Write(ref JsonWriter writer, {shown} value)'");
        return null;
    }

    // An enum by its names. Null if one of them can't be used.
    public ValueModel? ReadEnum(string converter, INamedTypeSymbol type)
    {
        if (EnumReader.Read(type, out string? problem) is { } names)
            return new ValueModel(ValueKind.NamedEnum, SymbolNames.Of(type), type.Name, CanBeNull: false) { Names = names };
        Problem = (converter, problem!);
        return null;
    }

    private ValueModel? ReadNullableEnum(ITypeSymbol converter, ITypeSymbol type)
    {
        ITypeSymbol value = type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable ? nullable.TypeArguments[0] : type;
        if (value is not INamedTypeSymbol { TypeKind: TypeKind.Enum } named || !IsFor(converter, value))
        {
            Problem = (converter.Name, $"it is for another type than {type.ToDisplayString()}");
            return null;
        }

        ValueModel? model = ReadEnum(converter.Name, named);
        return model is null || Same(value, type) ? model : NullableOf(model, type);
    }

    private static ValueModel NullableOf(ValueModel value, ITypeSymbol type) =>
        new(ValueKind.Nullable, SymbolNames.Of(type), $"Nullable{value.ReadableName}", CanBeNull: true) { Element = value };

    // System.Text.Json's own one, which stands for Odinson's.
    private static bool IsForEnumNames(ITypeSymbol converter) =>
        converter.Name == "JsonStringEnumConverter" && converter.ContainingNamespace?.ToDisplayString() == WellKnownNames.AttributeNamespace;

    // The one without a type argument is for every enum.
    private static bool IsFor(ITypeSymbol converter, ITypeSymbol value) => converter is not INamedTypeSymbol { IsGenericType: true } generic || Same(generic.TypeArguments[0], value);

    private bool Accepts(ITypeSymbol converter, ITypeSymbol type) =>
        Methods(converter, "Read").Any(method => IsReader(method) && Same(method.ReturnType, type)) &&
        Methods(converter, "Write").Any(method => IsWriter(method) && Same(method.Parameters[1].Type, type));

    private System.Collections.Generic.IEnumerable<IMethodSymbol> Methods(ITypeSymbol converter, string name) =>
        converter.GetMembers(name).OfType<IMethodSymbol>()
            .Where(method => method is { IsStatic: true, IsGenericMethod: false } && compilation.IsSymbolAccessibleWithin(method, user));

    private static bool IsReader(IMethodSymbol method) =>
        method.Parameters.Length == 1 && method is { RefKind: RefKind.None } && IsReference(method.Parameters[0], WellKnownNames.Reader);

    private static bool IsWriter(IMethodSymbol method) =>
        method is { ReturnsVoid: true, Parameters.Length: 2 } && IsReference(method.Parameters[0], WellKnownNames.Writer) &&
        method.Parameters[1].RefKind is RefKind.None or RefKind.In;

    private static bool IsReference(IParameterSymbol parameter, string type) => parameter.RefKind == RefKind.Ref && parameter.Type.ToDisplayString() == type;

    private static bool Same(ITypeSymbol left, ITypeSymbol right) => SymbolEqualityComparer.Default.Equals(left, right);

    private static bool IsOfSystemTextJson(ITypeSymbol converter)
    {
        for (INamedTypeSymbol? level = converter.BaseType; level is not null; level = level.BaseType)
        {
            if (level.Name == "JsonConverter" && level.ContainingNamespace.ToDisplayString() == WellKnownNames.AttributeNamespace)
                return true;
        }

        return false;
    }

    private static ValueModel Create(ITypeSymbol converter, ITypeSymbol type) =>
        new(ValueKind.Converted, SymbolNames.Of(type), $"{type.Name}With{converter.Name}", CanBeNull: !type.IsValueType || type.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T)
        {
            Converter = SymbolNames.Of(converter),
            CanHoldObjects = true,
            MayBeLazy = type.IsReferenceType,
        };
}
