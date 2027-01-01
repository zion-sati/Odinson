using System.Diagnostics;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Odinson.Benchmarks;

namespace Odinson.SimdjsonBenchmarks;

// Reads the file over and over, or writes what it read from it, and prints the best time of several rounds and a sum of all
// that was read. After writing, the sum is of what is read back from the result.
internal static class Program
{
    private const int Rounds = 60;
    private const int RunsPerRound = 20;

    public static int Main(string[] args)
    {
        if (args is not ["Odinson" or "SystemTextJson", "read" or "write", _])
        {
            Console.Error.WriteLine("Usage: Odinson.SimdjsonBenchmarks <Odinson or SystemTextJson> <read or write> <file>");
            return 1;
        }

        string library = args[0];
        byte[] json = File.ReadAllBytes(args[2]);
        Func<byte[], Tweets> read = library == "Odinson"
            ? utf8 => Tweets.FromJson(utf8)!
            : utf8 => JsonSerializer.Deserialize(utf8, TweetsContext.Default.Tweets)!;

        if (args[1] == "read")
        {
            Console.WriteLine($"{library} {Measure(() => read(json)):F1} us, sum {Sum(read(json))}");
            return 0;
        }

        Tweets tweets = read(json);
        var options = new JsonSerializerOptions { Encoder = Escaping.IsRelaxed ? JavaScriptEncoder.UnsafeRelaxedJsonEscaping : null };
        JsonTypeInfo<Tweets> type = new TweetsContext(options).Tweets;
        Func<byte[]> write = library == "Odinson"
            ? () => tweets.ToJsonUtf8Bytes()
            : () => JsonSerializer.SerializeToUtf8Bytes(tweets, type);
        double time = Measure(() => write());
        byte[] written = write();
        Console.WriteLine($"{library} writing {written.Length} bytes in {time:F1} us, sum {Sum(read(written))}");
        return 0;
    }

    // The microseconds of one run.
    private static double Measure(Action run)
    {
        WarmUp.Run(run);
        TimeSpan best = TimeSpan.MaxValue;
        for (int round = 0; round < Rounds; round++)
        {
            long start = Stopwatch.GetTimestamp();
            for (int i = 0; i < RunsPerRound; i++)
                run();
            TimeSpan time = Stopwatch.GetElapsedTime(start);
            best = time < best ? time : best;
        }

        return best.TotalMicroseconds / RunsPerRound;
    }

    private static ulong Sum(Tweets tweets)
    {
        ulong sum = 0;
        foreach (Tweet tweet in tweets.Statuses)
        {
            User user = tweet.User;
            sum += tweet.Id + tweet.RetweetCount + tweet.FavoriteCount + Length(tweet.CreatedAt) + Length(tweet.Text);
            sum += user.Id + user.FollowersCount + user.FriendsCount + user.StatusesCount + (user.Verified ? 1UL : 0);
            sum += Length(user.Name) + Length(user.ScreenName) + Length(user.Location) + Length(user.Description);
        }

        return sum;
    }

    // As UTF-8, which the C++ program has.
    private static ulong Length(string text) => (ulong)Encoding.UTF8.GetByteCount(text);
}
