using System.Diagnostics;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Odinson.Benchmarks;
using Odinson.SimdjsonBenchmarks;

namespace Odinson.RustBenchmarks;

// Reads a file over and over for two seconds and then writes what it read, and prints the mean of all runs, so the garbage
// collector's share is in it. The sum of all that was read shows that the other libraries read the same.
internal static class Program
{
    private static readonly TimeSpan s_duration = TimeSpan.FromSeconds(2);

    // What a run made, so that no compiler can leave it out.
    private static object? s_made;

    public static int Main(string[] args)
    {
        if (args is ["make-products", var list, var target])
        {
            File.WriteAllBytes(target, MakeProducts(File.ReadAllBytes(list)));
            return 0;
        }

        if (args is not ["Odinson" or "SystemTextJson", "twitter" or "products" or "github_events" or "citm_catalog", var file])
        {
            Console.Error.WriteLine("Usage: Odinson.RustBenchmarks <Odinson or SystemTextJson> <twitter, products, github_events or citm_catalog> <file>");
            return 1;
        }

        bool isOdinson = args[0] == "Odinson";
        string name = $"{args[0]} {args[1]}";
        byte[] json = File.ReadAllBytes(file);
        switch (args[1])
        {
            case "twitter":
                JsonTypeInfo<Tweets> tweets = new TweetsContext(Options(null)).Tweets;
                Race<Tweets>(name, 20, json,
                    isOdinson ? static utf8 => Tweets.FromJson(utf8)! : utf8 => JsonSerializer.Deserialize(utf8, tweets)!,
                    isOdinson ? static value => value.ToJsonUtf8Bytes() : value => JsonSerializer.SerializeToUtf8Bytes(value, tweets), Sums.Of);
                break;
            case "products":
                JsonTypeInfo<Products> products = new ProductsContext(Options(JsonNamingPolicy.CamelCase)).Products;
                Race<Products>(name, 1000, json,
                    isOdinson ? static utf8 => Products.FromJson(utf8)! : utf8 => JsonSerializer.Deserialize(utf8, products)!,
                    isOdinson ? static value => value.ToJsonUtf8Bytes() : value => JsonSerializer.SerializeToUtf8Bytes(value, products), Sums.Of);
                break;
            case "github_events":
                JsonTypeInfo<List<GitHubEvent>> events = new GitHubContext(Options(JsonNamingPolicy.SnakeCaseLower)).ListGitHubEvent;
                Race<List<GitHubEvent>>(name, 200, json,
                    isOdinson ? static utf8 => List<GitHubEvent>.FromJson(utf8)! : utf8 => JsonSerializer.Deserialize(utf8, events)!,
                    isOdinson ? static value => value.ToJsonUtf8Bytes() : value => JsonSerializer.SerializeToUtf8Bytes(value, events), Sums.Of);
                break;
            default:
                JsonTypeInfo<Catalog> catalog = new CatalogContext(Options(JsonNamingPolicy.CamelCase)).Catalog;
                Race<Catalog>(name, 20, json,
                    isOdinson ? static utf8 => Catalog.FromJson(utf8)! : utf8 => JsonSerializer.Deserialize(utf8, catalog)!,
                    isOdinson ? static value => value.ToJsonUtf8Bytes() : value => JsonSerializer.SerializeToUtf8Bytes(value, catalog), Sums.Of);
                break;
        }

        return 0;
    }

    // Text outside ASCII is written as it is, as the Rust libraries write it.
    private static JsonSerializerOptions Options(JsonNamingPolicy? names) =>
        new() { PropertyNamingPolicy = names, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private static void Race<T>(string name, int runs, byte[] json, Func<byte[], T> read, Func<T, byte[]> write, Func<T, ulong> sum)
    {
        T value = read(json);
        Measure($"{name} read", runs, () => s_made = read(json), sum(value), json.Length);
        byte[] written = write(value);
        Measure($"{name} write", runs, () => s_made = write(value), sum(read(written)), written.Length);
    }

    private static void Measure(string name, int runs, Action run, ulong sum, int bytes)
    {
        WarmUp.Run(run);
        GC.Collect();
        long total = 0;
        long start = Stopwatch.GetTimestamp();
        do
        {
            for (int i = 0; i < runs; i++)
                run();
            total += runs;
        }
        while (Stopwatch.GetElapsedTime(start) < s_duration);
        Console.WriteLine($"{name} {Stopwatch.GetElapsedTime(start).TotalMicroseconds / total:F2} us, {bytes} bytes, sum {sum}");
    }

    // The answer of HTTP Arena's JSON test to a request for 50 products.
    private static byte[] MakeProducts(byte[] list)
    {
        List<Product> items = JsonSerializer.Deserialize(list, new ProductsContext(Options(JsonNamingPolicy.CamelCase)).ListProduct)!;
        foreach (Product item in items)
            item.Total = item.Price * item.Quantity * 3;
        return new Products { Items = items, Count = items.Count }.ToJsonUtf8Bytes();
    }
}
