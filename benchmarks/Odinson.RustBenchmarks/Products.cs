using System.Text.Json.Serialization;

namespace Odinson.RustBenchmarks;

// Fifty products of an online shop, from the list of HTTP Arena. Every member is read and written.
[Json(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UseRelaxedEscaping = true)]
public sealed partial class Products
{
    public List<Product> Items { get; set; } = [];
    public int Count { get; set; }
}

[Json(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UseRelaxedEscaping = true)]
public sealed partial class Product
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Category { get; set; } = "";
    public int Price { get; set; }
    public int Quantity { get; set; }
    public bool Active { get; set; }
    public List<string> Tags { get; set; } = [];
    public Rating Rating { get; set; }
    public long Total { get; set; }
}

[Json(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UseRelaxedEscaping = true)]
public partial struct Rating
{
    public int Score { get; set; }
    public int Count { get; set; }
}

[JsonSerializable(typeof(Products))]
[JsonSerializable(typeof(List<Product>))]
internal sealed partial class ProductsContext : JsonSerializerContext;
