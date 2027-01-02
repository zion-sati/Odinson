using System.Text.Json.Serialization;
using Odinson.Tests.Generation;

[assembly: Json(typeof(AnyCasePage<int>), PropertyNameCaseInsensitive = true)]

namespace Odinson.Tests.Generation;

// Names of each length up to what eight bytes and their overlap need.
[Json(PropertyNameCaseInsensitive = true)]
public sealed partial record AnyCase
{
    public int A { get; set; }
    public int Id { get; set; }
    public int Kind { get; set; }
    public string? Size { get; set; }
    public int Name_1 { get; set; }
    public int Zebra { get; set; }

    [JsonPropertyName("@[{`z")]
    public int Signs { get; set; }

    public int TheLongestName { get; set; }
    public List<int>? Numbers { get; set; }
    public AnyCase? Inner { get; set; }
}

// Letters outside of ASCII, some of them with cases of different lengths in UTF-8, and some that only look like ASCII's.
[Json(PropertyNameCaseInsensitive = true)]
public sealed partial record AnyCaseLetters
{
    [JsonPropertyName("Größe")]
    public int Size { get; set; }

    [JsonPropertyName("Σ")]
    public int Sigma { get; set; }

    [JsonPropertyName("\u2C7E")]
    public int Short { get; set; }

    [JsonPropertyName("\U00010400x")]
    public int Pair { get; set; }

    [JsonPropertyName("\u0131d")]
    public int Dotless { get; set; }

    [JsonPropertyName("\u017Fum")]
    public int LongS { get; set; }

    [JsonPropertyName("\u212Aelvin")]
    public int Kelvin { get; set; }

    public int Kind { get; set; }
}

[Json(PropertyNameCaseInsensitive = true)]
public sealed partial record AnyCaseOneLetter([property: JsonPropertyName("é")] int Value);

[Json(PropertyNameCaseInsensitive = true)]
public sealed partial record AnyCaseEscapes
{
    [JsonPropertyName("a\n")]
    public int Line { get; set; }

    [JsonPropertyName("x+")]
    public int Plus { get; set; }

    [JsonPropertyName("\\n")]
    public int Backslash { get; set; }
}

[Json(PropertyNameCaseInsensitive = true)]
public sealed partial record AnyCaseConstructor(int Id, string? Name = "none")
{
    public int More { get; init; }
}

[Json(PropertyNameCaseInsensitive = true)]
public sealed partial record AnyCaseRequired
{
    public required int Id { get; set; }
    public required string Name { get; set; }
}

[Json(PropertyNameCaseInsensitive = true)]
public sealed partial record AnyCaseExtra
{
    public int Id { get; set; }

    [JsonIgnore]
    public int Ignored { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonAny>? Rest { get; set; }
}

[Json(PropertyNameCaseInsensitive = true)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed partial record AnyCaseStrict
{
    public int Id { get; set; }

    [JsonIgnore]
    public int Ignored { get; set; }

    public int ReadOnly => 5;
}

[Json(PropertyNameCaseInsensitive = true)]
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(AnyCaseDerived), "derived")]
public partial record AnyCaseBase
{
    public string? Kind { get; set; }
}

[Json(PropertyNameCaseInsensitive = true)]
public sealed partial record AnyCaseDerived : AnyCaseBase
{
    public int Id { get; set; }
}

public sealed class AnyCasePage<T>
{
    public T? Item { get; set; }
    public int Count { get; set; }
}
