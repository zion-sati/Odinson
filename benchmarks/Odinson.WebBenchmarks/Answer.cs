using System.Text.Json.Serialization;

namespace Odinson.WebBenchmarks;

// The types of HTTP Arena's test.
public sealed class Item
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Category { get; set; } = "";
    public int Price { get; set; }
    public int Quantity { get; set; }
    public bool Active { get; set; }
    public List<string> Tags { get; set; } = [];
    public Rating Rating { get; set; } = new();
}

[Json(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
public sealed partial class Rating
{
    public int Score { get; set; }
    public int Count { get; set; }
}

[Json(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
public sealed partial class ItemWithTotal
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Category { get; set; } = "";
    public int Price { get; set; }
    public int Quantity { get; set; }
    public bool Active { get; set; }
    public List<string> Tags { get; set; } = [];
    public Rating Rating { get; set; } = new();
    public long Total { get; set; }
}

[Json(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
public sealed partial record Answer(IReadOnlyList<ItemWithTotal> Items, int Count)
{
    public static Answer Create(List<Item> items, int count, int multiplier)
    {
        var result = new ItemWithTotal[Math.Clamp(count, 0, items.Count)];
        for (int i = 0; i < result.Length; i++)
        {
            Item item = items[i];
            result[i] = new ItemWithTotal
            {
                Id = item.Id,
                Name = item.Name,
                Category = item.Category,
                Price = item.Price,
                Quantity = item.Quantity,
                Active = item.Active,
                Tags = item.Tags,
                Rating = item.Rating,
                Total = item.Price * item.Quantity * multiplier,
            };
        }

        return new Answer(result, result.Length);
    }
}

[JsonSerializable(typeof(Answer))]
[JsonSerializable(typeof(List<Item>))]
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
public partial class ArenaContext : JsonSerializerContext;
