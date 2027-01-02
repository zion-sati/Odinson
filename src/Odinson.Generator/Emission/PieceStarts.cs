using Odinson.Generator.Model;

namespace Odinson.Generator.Emission;

// The expression that begins a value in pieces.
internal sealed class PieceStarts(ValueMethods methods)
{
    private const string Documents = "global::Odinson.Documents";

    // Null if a value of this kind is always read as a whole.
    public string? Start(ValueModel value) => value.Kind switch
    {
        ValueKind.Nullable => Start(value.Element!),
        ValueKind.JsonType when value.CanHoldCollections => value.Extensions is null ? $"{Documents}.JsonPieces.Of<{value.TypeName}>()" : $"global::{value.Extensions}.StartJsonPieces()",
        ValueKind.Array or ValueKind.List or ValueKind.Set => $"new {Documents}.Json{value.Kind}Pieces<{value.Element!.TypeName}>(Read{methods.NameOf(value)})",
        ValueKind.Dictionary => $"new {Documents}.JsonDictionaryPieces<{value.Key!.TypeName}, {value.Element!.TypeName}>(Read{methods.NameOf(value)})",
        _ => null,
    };
}
