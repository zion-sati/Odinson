using System.Text.Json.Serialization;

namespace Odinson.Tests.Generation;

// Constructors with parameters whose members have a condition: the last one, one before another of its type, and one between others.
[Json]
public partial record LastArgument(string Name, [property: JsonIgnore] int Count = 3);

[Json]
public partial record FirstArgument([property: JsonIgnore] int Count = 3, int Size = 4);

[Json]
public partial record MiddleArgument(string Name, [property: JsonIgnore] int Count = 3, int Size = 4);

[Json]
public partial record LastReadArgument(string Name, [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenReading)] int Count = 3);

[Json]
public partial record FirstReadArgument([property: JsonIgnore(Condition = JsonIgnoreCondition.WhenReading)] int Count = 3, int Size = 4);

[Json]
public partial record MiddleReadArgument(string Name, [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenReading)] int Count = 3, int Size = 4);

// Parameters without default values, of types that Odinson can't read too.
[Json]
public partial record PlainArguments([property: JsonIgnore] object? Tag, int Size, [property: JsonIgnore] int Count, [property: JsonIgnore] DateTime Time, string Name);

[Json]
public partial record ManyArguments([property: JsonIgnore] string Text = "a\"b", [property: JsonIgnore] char Letter = 'c', [property: JsonIgnore] DayOfWeek Day = DayOfWeek.Friday,
    [property: JsonIgnore] long? Maybe = 5, [property: JsonIgnore] long? Nothing = null, [property: JsonIgnore] double Number = 1.5, [property: JsonIgnore] TimeSpan Time = default,
    string @class = "x", [property: JsonIgnore] bool @event = true);

// The shorter constructor would fit the members that are read.
[Json]
public partial class TwoConstructors
{
    public TwoConstructors(string name) => Used = $"short {name}";

    [JsonConstructor]
    public TwoConstructors(string name, string? note = null, int count = 3) => (Name, Used) = (name, $"long {name} {note} {count}");

    public string? Name { get; }

    [JsonIgnore]
    public string? Note => null;

    [JsonIgnore]
    public int Count => 0;

    [JsonIgnore]
    public string Used { get; }
}

// Nullable bool and char defaults unbox to bool and char, so without a cast another overload with the value type would win.
[Json]
public partial class NullableFlagConstructors
{
    public NullableFlagConstructors(string name, bool flag) => (Name, Flag, Used) = (name, flag, $"plain {name} {flag}");

    [JsonConstructor]
    public NullableFlagConstructors(string name, bool? flag = true) => (Name, Flag, Used) = (name, flag, $"nullable {name} {flag}");

    public string Name { get; }

    [JsonIgnore]
    public bool? Flag { get; }

    [JsonIgnore]
    public string Used { get; }
}

[Json]
public partial class NullableLetterConstructors
{
    public NullableLetterConstructors(string name, char letter) => (Name, Letter, Used) = (name, letter, $"plain {name} {letter}");

    [JsonConstructor]
    public NullableLetterConstructors(string name, char? letter = 'x') => (Name, Letter, Used) = (name, letter, $"nullable {name} {letter}");

    public string Name { get; }

    [JsonIgnore]
    public char? Letter { get; }

    [JsonIgnore]
    public string Used { get; }
}
