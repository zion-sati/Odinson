using System.ComponentModel;

namespace Odinson.Documents;

/// <summary>For generated code: writes a collection of a large document. A type and not a delegate, as a program that never
/// writes one in parts would contain the delegate too.</summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public interface IJsonPartWriter<in T>
{
    /// <summary>Writes a collection with some of the elements.</summary>
    static abstract void Write(ref JsonWriter writer, T values);
}
