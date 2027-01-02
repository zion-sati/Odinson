using System.Text.Json.Serialization;
using Odinson.Tests.Generation;

namespace Odinson.Tests.Streams;

[Json]
public readonly partial record struct PiecedPlace(int X, int Y);

[Json]
public sealed partial class PiecedLine
{
    public string? Text { get; set; }
    public PiecedPlace[]? Places { get; set; }
}

[Json]
public sealed partial class Pieced
{
    public int Count { get; set; }
    public List<int>? Numbers { get; set; }
    public string?[]? Names { get; set; }
    public List<PiecedLine?>? Lines { get; set; }
    public Dictionary<string, PiecedLine?>? ByName { get; set; }
    public Dictionary<int, IReadOnlyList<int>?>? ByNumber { get; set; }
    public HashSet<int>? Set { get; set; }
    public IReadOnlyList<int[]?>? Nested { get; set; }
    public Pieced? Inner { get; set; }
    public PiecedPlace Place { get; set; }
    public PiecedPlace? MaybePlace { get; set; }
    public PiecedPlace?[]? Places { get; set; }
}

[Json]
public sealed partial record PiecedStrictly([property: JsonRequired] int Id, List<int>? Values)
{
    public List<string> Names { get; init; } = ["none"];
    public PiecedStrictly? Inner { get; init; }

    [JsonExtensionData]
    [System.Text.Json.Serialization.JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<string, JsonAny>? Rest { get; set; }
}

[Json]
public sealed partial record PiecedList(string? Text, List<PiecedBase>? Items);

[Json]
[JsonDerivedType(typeof(PiecedA), "a")]
[JsonDerivedType(typeof(PiecedB), "b")]
public partial record PiecedBase;

[Json]
public sealed partial record PiecedA(List<int>? A) : PiecedBase;

[Json]
public sealed partial record PiecedB(List<int>? B) : PiecedBase;

[Json]
public sealed partial class PiecedWithErrors
{
    public int Count { get; set; }
    public List<int>? Numbers { get; set; }
    public List<PiecedStrictSize>? Strict { get; set; }
}

[Json]
public sealed partial class PiecedStrictSize(int size)
{
    public int Size { get; } = size >= 0 ? size : throw new ArgumentOutOfRangeException(nameof(size));
}

[Json]
public sealed partial class PiecedLongValues
{
    public List<string>? Texts { get; set; }
    public byte[][]? Bytes { get; set; }
    public HashSet<string>? Set { get; set; }
    public Dictionary<string, string>? ByName { get; set; }
    public List<PiecedLongValues>? Inner { get; set; }
    public Dictionary<int, List<string>>? Lists { get; set; }
}

[Json]
public sealed partial class PiecedTree
{
    public int Id { get; set; }
    public Dictionary<string, PiecedTree?>? ByName { get; set; }
}
