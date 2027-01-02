using Odinson.Reading;

namespace Odinson.Documents;

// What was read of a large document before the rest. Abstract, so that a program that never reads one in pieces doesn't contain
// what that takes.
internal abstract class LargeValues
{
    // The collection that belongs to this position of what is read now, or null.
    public abstract object? CollectionAt(int position);

    // For an error in what is read now. Says where that is in the document, unless it is where the reader says.
    public virtual void Throw(JsonError error, int position, JsonFault? fault)
    {
    }
}
