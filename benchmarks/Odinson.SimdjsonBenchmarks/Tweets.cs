using System.Text.Json.Serialization;

namespace Odinson.SimdjsonBenchmarks;

// The members that simdjson's own test reads. A tweet in the file has many more.
[Json(UseRelaxedEscaping = Escaping.IsRelaxed)]
public sealed partial class Tweets
{
    [JsonPropertyName("statuses")]
    public List<Tweet> Statuses { get; set; } = [];
}

[Json(UseRelaxedEscaping = Escaping.IsRelaxed)]
public sealed partial class Tweet
{
    [JsonPropertyName("created_at")]
    public string CreatedAt { get; set; } = "";

    [JsonPropertyName("id")]
    public ulong Id { get; set; }

    [JsonPropertyName("text")]
    public string Text { get; set; } = "";

    [JsonPropertyName("user")]
    public User User { get; set; } = new();

    [JsonPropertyName("retweet_count")]
    public ulong RetweetCount { get; set; }

    [JsonPropertyName("favorite_count")]
    public ulong FavoriteCount { get; set; }
}

[Json(UseRelaxedEscaping = Escaping.IsRelaxed)]
public sealed partial class User
{
    [JsonPropertyName("id")]
    public ulong Id { get; set; }

    [JsonPropertyName("name")]
    public string Name { get; set; } = "";

    [JsonPropertyName("screen_name")]
    public string ScreenName { get; set; } = "";

    [JsonPropertyName("location")]
    public string Location { get; set; } = "";

    [JsonPropertyName("description")]
    public string Description { get; set; } = "";

    [JsonPropertyName("verified")]
    public bool Verified { get; set; }

    [JsonPropertyName("followers_count")]
    public ulong FollowersCount { get; set; }

    [JsonPropertyName("friends_count")]
    public ulong FriendsCount { get; set; }

    [JsonPropertyName("statuses_count")]
    public ulong StatusesCount { get; set; }
}

[JsonSerializable(typeof(Tweets))]
internal sealed partial class TweetsContext : JsonSerializerContext;
