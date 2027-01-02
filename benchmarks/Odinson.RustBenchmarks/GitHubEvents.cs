using System.Text.Json.Serialization;
using Odinson.RustBenchmarks;

[assembly: Json(typeof(List<GitHubEvent>), UseRelaxedEscaping = true)]

namespace Odinson.RustBenchmarks;

// What a program keeps of GitHub's public events: all but the payload.
[Json(PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower, UseRelaxedEscaping = true)]
public sealed partial class GitHubEvent
{
    public string Type { get; set; } = "";
    public string CreatedAt { get; set; } = "";
    public Account Actor { get; set; } = new();
    public Repository Repo { get; set; } = new();
    public bool Public { get; set; }
    public Account? Org { get; set; }
    public string Id { get; set; } = "";
}

[Json(PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower, UseRelaxedEscaping = true)]
public sealed partial class Account
{
    public string GravatarId { get; set; } = "";
    public string Login { get; set; } = "";
    public string AvatarUrl { get; set; } = "";
    public string Url { get; set; } = "";
    public uint Id { get; set; }
}

[Json(PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower, UseRelaxedEscaping = true)]
public sealed partial class Repository
{
    public string Url { get; set; } = "";
    public uint Id { get; set; }
    public string Name { get; set; } = "";
}

[JsonSerializable(typeof(List<GitHubEvent>))]
internal sealed partial class GitHubContext : JsonSerializerContext;
