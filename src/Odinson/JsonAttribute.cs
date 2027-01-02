using System.Text.Json.Serialization;

namespace Odinson;

/// <summary>Generates a JSON reader and writer: for a partial type that has it, or for a type that an assembly lists, such as
/// [assembly: Json(typeof(Page&lt;Order&gt;))].</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Assembly, AllowMultiple = true, Inherited = false)]
public sealed class JsonAttribute : Attribute
{
    /// <summary>For the type that it stands on.</summary>
    public JsonAttribute()
    {
    }

    /// <summary>For a type that can't have the attribute itself, as it is generic or belongs to another assembly. It stands on
    /// the assembly then, and holds for this project only.</summary>
    /// <param name="type">The type, with its type arguments.</param>
    public JsonAttribute(Type type) => Type = type;

    /// <summary>The listed type. Null where the attribute stands on a type.</summary>
    public Type? Type { get; }

    /// <summary>How member names become JSON names. JsonPropertyName overrides it.</summary>
    public JsonKnownNamingPolicy PropertyNamingPolicy { get; set; }

    /// <summary>Whether names are found whatever their case, so that "ID" and "id" are both read into Id. Two members whose names
    /// differ only in case are an error then. Writing is not changed.</summary>
    public bool PropertyNameCaseInsensitive { get; set; }

    /// <summary>When a member is left out in writing. JsonIgnore overrides it, on a member and on the type. A value in a list or
    /// dictionary is always written.</summary>
    public JsonIgnoreCondition DefaultIgnoreCondition { get; set; }

    /// <summary>Whether the enums in this type's members are written by name. A JsonConverter on a member overrides it.</summary>
    public bool UseStringEnumConverter { get; set; }

    /// <summary>Whether this type's strings and names are written with no more escapes than UnsafeRelaxedJsonEscaping of
    /// System.Text.Json leaves: letters of all languages stay as they are, and so do &lt;, &gt;, &amp;, ' and +. Such JSON must not be
    /// put into HTML or a script as it is.</summary>
    public bool UseRelaxedEscaping { get; set; }

    /// <summary>What to write for an object that contains itself, directly or through others. IgnoreCycles writes null in its
    /// place. Without it, such an object is an error. The other values of the enum are not supported.</summary>
    public JsonKnownReferenceHandler ReferenceHandler { get; set; }
}
