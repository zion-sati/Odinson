using System.Text.Json.Serialization;
using Odinson.Tests.Generation;

[assembly: Json(typeof(Labeled<string>), UseRelaxedEscaping = true)]
[assembly: Json(typeof(Dictionary<string, char>), UseRelaxedEscaping = true)]

namespace Odinson.Tests.Generation;

public sealed class Labeled<T>
{
    [JsonPropertyName("ラベル")]
    public T? Label { get; set; }
}

public enum Dish
{
    [JsonStringEnumMemberName("寿司 & <酒>")]
    Sushi,

    [JsonStringEnumMemberName("crème brûlée 😀")]
    Dessert,
}

// Each place where a type can have text.
[Json(UseRelaxedEscaping = true, UseStringEnumConverter = true)]
public sealed partial class Relaxed
{
    [JsonPropertyName("名前")]
    public string? Name { get; set; }

    [JsonPropertyName("<b> & 'c' + \"d\" 😀")]
    public int Number { get; set; }

    public string Text { get; set; } = "";
    public char Letter { get; set; }
    public char? MaybeLetter { get; set; }
    public Uri? Address { get; set; }
    public List<string?>? List { get; set; }
    public Dictionary<string, string?>? Map { get; set; }
    public Dish Dish { get; set; }
    public Dictionary<Dish, int>? Counts { get; set; }
}

[Json(UseRelaxedEscaping = true)]
public sealed partial class RelaxedOutside
{
    public string Text { get; set; } = "";
    public Dense? Inner { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonAny>? Rest { get; set; }
}

[Json]
public sealed partial class RelaxedInside
{
    public string Text { get; set; } = "";
    public Relaxed? Inner { get; set; }
}

[Json(UseRelaxedEscaping = true)]
[JsonPolymorphic(TypeDiscriminatorPropertyName = "種類")]
[JsonDerivedType(typeof(RelaxedCat), "猫 & <b>")]
public abstract partial class RelaxedAnimal
{
    public string Name { get; set; } = "";
}

[Json(UseRelaxedEscaping = true)]
public sealed partial class RelaxedCat : RelaxedAnimal
{
    public string Sound { get; set; } = "";
}
