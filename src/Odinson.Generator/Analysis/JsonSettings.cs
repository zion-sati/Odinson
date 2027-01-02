using System.Linq;
using Microsoft.CodeAnalysis;

namespace Odinson.Generator.Analysis;

// What a type's [Json] attribute says, be it on the type or in a list.
internal sealed class JsonSettings(ITypeSymbol type, TypeList list)
{
    private readonly AttributeData _attribute = type.GetAttributes().FirstOrDefault(TypeList.IsJsonAttribute) ?? list.AttributeOf(type);

    public int PropertyNamingPolicy => Named("PropertyNamingPolicy") as int? ?? 0;

    public bool PropertyNameCaseInsensitive => Named("PropertyNameCaseInsensitive") is true;

    // The number of a JsonIgnoreCondition.
    public int DefaultIgnoreCondition => Named("DefaultIgnoreCondition") as int? ?? JsonIgnoreConditions.Never;

    // The number of a JsonKnownReferenceHandler.
    public int ReferenceHandler => Named("ReferenceHandler") as int? ?? 0;

    public bool UseStringEnumConverter => Named("UseStringEnumConverter") is true;

    public bool UseRelaxedEscaping => Named("UseRelaxedEscaping") is true;

    private object? Named(string property) => _attribute.NamedArguments.FirstOrDefault(argument => argument.Key == property).Value.Value;
}
