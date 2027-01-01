using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Odinson.Tests.Generation;

public sealed class RelaxedEscapingTests
{
    private const string Text = "寿司 & <b>café</b> 'a' + \"b\" \\ \n\u0001\u3000 😀 \ud83d";

    private static readonly JsonSerializerOptions s_relaxed = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() },
    };

    [Fact]
    public void EveryTextOfTheTypeIsWrittenAsTheReferenceWritesIt()
    {
        var value = new Relaxed
        {
            Name = Text, Number = 1, Text = Text, Letter = '漢', MaybeLetter = '<', Address = new Uri("https://example.com/食?a=b&c=d", UriKind.Absolute),
            List = [Text, null, ""], Map = new() { [Text] = Text, ["食"] = null }, Dish = Dish.Dessert, Counts = new() { [Dish.Sushi] = 1, [Dish.Dessert] = 2 },
        };

        Judge.Write(value, s_relaxed);
        Judge.Write(new Relaxed { Letter = '\ud83d' }, s_relaxed);
    }

    [Fact]
    public void AListedTypeCanHaveIt()
    {
        var labeled = new Labeled<string> { Label = Text };
        var letters = new Dictionary<string, char> { [Text] = '漢', ["a"] = '"' };

        Assert.Equal(JsonSerializer.Serialize(labeled, s_relaxed), labeled.ToJson());
        Assert.Equal(JsonSerializer.Serialize(letters, s_relaxed), letters.ToJson());
    }

    // The fast way to read looks for a name as it is written. Each other spelling must be found too.
    [Fact]
    public void NamesAreReadHoweverTheyAreEscaped()
    {
        var value = new Relaxed { Name = "a", Number = 7, Text = "漢", Letter = 'b', Dish = Dish.Dessert };

        foreach (JavaScriptEncoder encoder in (JavaScriptEncoder[])[JavaScriptEncoder.Default, JavaScriptEncoder.UnsafeRelaxedJsonEscaping])
        {
            string json = JsonSerializer.Serialize(value, new JsonSerializerOptions(s_relaxed) { Encoder = encoder });
            Relaxed read = Relaxed.FromJson(json)!;
            Assert.Equal(("a", 7, "漢", 'b', Dish.Dessert), (read.Name, read.Number, read.Text, read.Letter, read.Dish));
        }
    }

    [Fact]
    public void AnotherTypeInsideKeepsItsOwn()
    {
        Assert.Equal("""{"Text":"食","Inner":{"Text":"\u98DF","Number":0},"食":"\u98DF"}""", new RelaxedOutside
        {
            Text = "食", Inner = new Dense { Text = "食" }, Rest = new() { ["食"] = JsonAny.FromJson("\"食\"") },
        }.ToJson());
        Assert.StartsWith("""{"Text":"\u98DF","Inner":{"名前":"食",""", new RelaxedInside { Text = "食", Inner = new Relaxed { Name = "食" } }.ToJson());
    }

    [Fact]
    public void ADerivedTypeIsWrittenAsTheReferenceWritesIt()
    {
        RelaxedAnimal cat = new RelaxedCat { Name = "たま", Sound = "にゃあ <3" };

        Judge.Write(cat, s_relaxed);
        Assert.Equal("にゃあ <3", ((RelaxedCat)RelaxedAnimal.FromJson(cat.ToJson())!).Sound);
    }
}
