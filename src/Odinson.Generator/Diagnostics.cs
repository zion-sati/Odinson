using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace Odinson.Generator;

internal static class Diagnostics
{
    public static readonly DiagnosticDescriptor NotPartial = Error("ODIN001", "The type is not partial",
        "'{0}' must be partial, so that Odinson can add its methods");

    public static readonly DiagnosticDescriptor UnsupportedType = Error("ODIN002", "The type can't have [Json]",
        "'{0}' can't have [Json]: {1}");

    public static readonly DiagnosticDescriptor UnsupportedMember = Error("ODIN003", "The member's type is not supported",
        "The type '{1}' of '{0}' is not supported. {2}");

    public static readonly DiagnosticDescriptor UnsupportedAttribute = Error("ODIN004", "The attribute is not supported",
        "[{1}] on '{0}' is not supported yet");

    public static readonly DiagnosticDescriptor NoConstructor = Error("ODIN005", "No constructor to use",
        "'{0}' has no constructor that Odinson can choose. Give it one without parameters, or mark one with [JsonConstructor].");

    public static readonly DiagnosticDescriptor UnboundParameter = Error("ODIN006", "The constructor's parameter has no member",
        "The parameter '{1}' of the constructor of '{0}' has no member of the same name and type");

    public static readonly DiagnosticDescriptor SameName = Error("ODIN007", "Two members have the same JSON name",
        "Two members of '{0}' have the JSON name '{1}'");

    public static readonly DiagnosticDescriptor NotAccessible = Error("ODIN008", "The member is not accessible",
        "'{0}' has [JsonInclude], but Odinson's code can't access it");

    public static readonly DiagnosticDescriptor NotFilled = new("ODIN009", "The member is not read",
        "'{0}' has no setter, so it is written but not read. Give it one, or say so with [JsonIgnore].", "Odinson",
        DiagnosticSeverity.Info, isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor OldLanguage = Error("ODIN010", "The language version is too old",
        "Odinson needs C# 13 or later");

    public static readonly DiagnosticDescriptor RequiredIsIgnored = Error("ODIN011", "A required member is not read",
        "'{0}' is required, so it can't be left out of what is read");

    public static readonly DiagnosticDescriptor UnusableConverter = Error("ODIN012", "The converter can't be used",
        "The converter '{1}' of '{0}' can't be used: {2}");

    public static readonly DiagnosticDescriptor NoNumbers = Error("ODIN013", "There is no number to handle",
        "'{0}' has [JsonNumberHandling], but it is neither a number nor a collection of numbers");

    public static readonly DiagnosticDescriptor UnusableExtraMembers = Error("ODIN014", "The member can't keep unknown members",
        "'{0}' can't keep the members that its type doesn't know: {1}");
    public static readonly DiagnosticDescriptor UnusableDerivedTypes = Error("ODIN015", "The derived types can't be used",
        "The derived types of '{0}' can't be used: {1}");

    public static readonly DiagnosticDescriptor MixedReferenceHandling = Error("ODIN016", "The types handle references differently",
        "'{0}' contains '{1}', but only one of them has ReferenceHandler = IgnoreCycles in [Json]. It must be on both, or on neither.");

    public static readonly DiagnosticDescriptor UnsupportedReferenceHandler = Error("ODIN017", "The reference handler is not supported",
        "'{0}' can't use this ReferenceHandler. Odinson supports IgnoreCycles only. For Preserve, use System.Text.Json.");

    public static readonly DiagnosticDescriptor Misplaced = Error("ODIN018", "[Json] is in the wrong place",
        "[Json] can't be used like this: {0}");

    public static readonly DiagnosticDescriptor OldLanguageForList = Error("ODIN019", "The language version is too old for a list",
        "Listing a type with [assembly: Json(typeof(...))] needs C# 14 or later");

    public static readonly DiagnosticDescriptor OwnMethod = new("ODIN020", "The type's own method is called",
        "'{0}' has a '{1}' of its own, which is called in place of Odinson's", "Odinson", DiagnosticSeverity.Warning, isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor IgnoresAll = Error("ODIN021", "The type ignores all its members",
        "'{0}' can't ignore its members always. Use another JsonIgnoreCondition.");

    public static readonly DiagnosticDescriptor IdleCondition = new("ODIN022", "The condition has no effect",
        "WhenWriting and WhenReading have no effect as the DefaultIgnoreCondition of '{0}', as in System.Text.Json. Use [JsonIgnore] with them.",
        "Odinson", DiagnosticSeverity.Warning, isEnabledByDefault: true);
    public static readonly DiagnosticDescriptor HalfACharacter = Error("ODIN023", "The JSON name is no text",
        "The JSON name of '{0}' has half of a surrogate pair");

    public static readonly DiagnosticDescriptor IdleInference = new("ODIN024", "The switch has no effect",
        "InferClosedTypePolymorphism has no effect on '{0}', as its [JsonDerivedType] attributes say which derived types it has", "Odinson",
        DiagnosticSeverity.Warning, isEnabledByDefault: true);

    private static readonly Dictionary<string, DiagnosticDescriptor> ById = new[]
    {
        NotPartial, UnsupportedType, UnsupportedMember, UnsupportedAttribute, NoConstructor, UnboundParameter, SameName, NotAccessible, NotFilled, OldLanguage,
        RequiredIsIgnored, UnusableConverter, NoNumbers, UnusableExtraMembers, UnusableDerivedTypes,
        MixedReferenceHandling, UnsupportedReferenceHandler, Misplaced, OldLanguageForList, OwnMethod, IgnoresAll, IdleCondition, HalfACharacter, IdleInference,
    }.ToDictionary(static descriptor => descriptor.Id);

    public static DiagnosticDescriptor Find(string id) => ById[id];

    private static DiagnosticDescriptor Error(string id, string title, string message) =>
        new(id, title, message, "Odinson", DiagnosticSeverity.Error, isEnabledByDefault: true);
}
