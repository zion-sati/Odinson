namespace Odinson.Generator.Model;

// Everything the emitter needs to know of a [Json] type. It holds no symbols, which would keep whole compilations alive.
internal sealed record TypeModel(string TypeName, string FileName, bool IsValueType)
{
    // The class for its methods if it is listed and can't have them itself.
    public string? Extensions { get; init; }

    // The object in the methods that write it.
    public string Self => Extensions is null ? "this" : "self";

    // What a listed collection is. It has no members.
    public ValueModel? Collection { get; init; }

    public string? Namespace { get; init; }

    // Such as "partial record", from the outermost type to the type itself.
    public EquatableArray<string> Declarations { get; init; }

    // In the order in which they are written.
    public EquatableArray<MemberModel> Members { get; init; }

    // A constructor with parameters, or none.
    public bool HasConstructorParameters { get; init; }

    // For the parameters whose members are not read.
    public EquatableArray<ConstantArgumentModel> ConstantArguments { get; init; }

    public bool RejectsUnknownMembers { get; init; }

    // Whether names are found whatever their case.
    public bool IgnoresCase { get; init; }

    // The dictionary that keeps unknown members.
    public MemberModel? ExtraMembers { get; init; }

    // The names of members that the type has but does not read. They are not unknown.
    public EquatableArray<string> UnreadNames { get; init; }

    // It has no object of its own, so only members to write.
    public bool IsAbstract { get; init; }

    public DerivedTypesModel? DerivedTypes { get; init; }

    // It is in a list of derived types or has one. Its members are then read and written by methods of their own, which
    // the type with the list calls.
    public bool IsListed { get; init; }

    // Whether a base type has the method that writes them too, where this one can see it.
    public bool HidesListedWriting { get; init; }

    // The same for reading, which an abstract type can't do.
    public bool HidesListedReading { get; init; }

    // An object that contains itself is null there. Its objects and collections are only looked at if that can happen.
    public bool IgnoresCycles { get; init; }

    // Its names and strings have as few escapes as possible.
    public bool UsesRelaxedEscaping { get; init; }

    // Whether a base type is a [Json] type too, whose methods this one hides.
    public bool HidesBaseMethods { get; init; }
}
