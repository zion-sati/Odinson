namespace Odinson.Reading;

// Where a value stands in a longer document that is read value by value, for the error messages.
internal readonly record struct JsonOrigin(long Line, long Column, long? Index)
{
    // For a part of an object or array: where that stands, and how many of its elements came before.
    public string Path { get; init; } = "$";

    public int Before { get; init; }

    // Where it stands in the text that is read, if that has more before it.
    public int Start { get; init; }
}
