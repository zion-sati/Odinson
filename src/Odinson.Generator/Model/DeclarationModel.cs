namespace Odinson.Generator.Model;

// What the source says of a type with a base: its full name and the last part of its base's. Or an alias, which may stand for a
// base and has no type.
internal sealed record DeclarationModel(string BaseName, string? TypeName);
