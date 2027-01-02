using System.ComponentModel;
using Odinson.Documents;

namespace Odinson;

/// <summary>A type that reads and writes itself as JSON. Generated for types with [Json].</summary>
public interface IJson<TSelf>
    where TSelf : IJson<TSelf>
{
    /// <summary>Reads one value that is not null. After an error the result means nothing.</summary>
    static abstract TSelf ReadJson(ref JsonReader reader);

    /// <summary>For generated code: reads a value that is too large to be in memory as JSON. Null if only all of it at once can be read.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    static virtual JsonPieces? StartPieces() => null;

    /// <summary>Writes the value.</summary>
    void WriteJson(ref JsonWriter writer);
}
