using System.Text.Json.Serialization;

namespace Odinson.RustBenchmarks;

// The tickets of a concert hall: citm_catalog.json with the members it has in Rust's json-benchmark. All of them are read and written.
[Json(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UseRelaxedEscaping = true)]
public sealed partial class Catalog
{
    public Dictionary<uint, string> AreaNames { get; set; } = [];
    public Dictionary<uint, string> AudienceSubCategoryNames { get; set; } = [];
    public Dictionary<uint, string> BlockNames { get; set; } = [];
    public Dictionary<uint, Concert> Events { get; set; } = [];
    public List<Performance> Performances { get; set; } = [];
    public Dictionary<uint, string> SeatCategoryNames { get; set; } = [];
    public Dictionary<uint, string> SubTopicNames { get; set; } = [];
    public Dictionary<uint, string> SubjectNames { get; set; } = [];
    public Dictionary<uint, string> TopicNames { get; set; } = [];
    public Dictionary<uint, List<uint>> TopicSubTopics { get; set; } = [];
    public Dictionary<string, string> VenueNames { get; set; } = [];
}

[Json(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UseRelaxedEscaping = true)]
public sealed partial class Concert
{
    public string? Description { get; set; }
    public uint Id { get; set; }
    public string? Logo { get; set; }
    public string Name { get; set; } = "";
    public List<uint> SubTopicIds { get; set; } = [];
    public string? SubjectCode { get; set; }
    public string? Subtitle { get; set; }
    public List<uint> TopicIds { get; set; } = [];
}

[Json(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UseRelaxedEscaping = true)]
public sealed partial class Performance
{
    public uint EventId { get; set; }
    public uint Id { get; set; }
    public string? Logo { get; set; }
    public string? Name { get; set; }
    public List<Price> Prices { get; set; } = [];
    public List<SeatCategory> SeatCategories { get; set; } = [];
    public string? SeatMapImage { get; set; }
    public ulong Start { get; set; }
    public string VenueCode { get; set; } = "";
}

[Json(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UseRelaxedEscaping = true)]
public partial struct Price
{
    public uint Amount { get; set; }
    public uint AudienceSubCategoryId { get; set; }
    public uint SeatCategoryId { get; set; }
}

[Json(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UseRelaxedEscaping = true)]
public partial struct SeatCategory
{
    public List<Area> Areas { get; set; }
    public uint SeatCategoryId { get; set; }
}

[Json(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UseRelaxedEscaping = true)]
public partial struct Area
{
    public uint AreaId { get; set; }
    public List<uint> BlockIds { get; set; }
}

[JsonSerializable(typeof(Catalog))]
internal sealed partial class CatalogContext : JsonSerializerContext;
