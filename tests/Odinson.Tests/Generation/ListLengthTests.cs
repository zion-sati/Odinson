using System.Text.Json;

namespace Odinson.Tests.Generation;

[Json]
public partial record struct Mark(int X, string? Label);

[Json]
public partial record struct Wide(decimal A, decimal B, decimal C, string? D, string? E, string? F);

[Json]
public partial class Lists
{
    public List<int>? Numbers { get; set; }
    public List<string?>? Texts { get; set; }
    public List<Mark>? Spots { get; set; }
    public List<Wide>? Wides { get; set; }
    public List<double?>? Gaps { get; set; }
    public List<List<int>>? Nested { get; set; }
    public int[]? NumberArray { get; set; }
    public string?[]? TextArray { get; set; }
    public Mark[]? SpotArray { get; set; }
    public Wide[]? WideArray { get; set; }
    public Lists?[]? Inner { get; set; }
}

// The first sixteen elements are read onto the stack. The result must not depend on how many there are.
public sealed class ListLengthTests
{
    private const int Longest = 70;

    [Fact]
    public void AListOfEveryLengthIsRead()
    {
        for (int length = 0; length <= Longest; length++)
        {
            Lists lists = Create(length);
            string json = JsonSerializer.Serialize(lists);
            Lists read = Lists.FromJson(json)!;

            Assert.Equal(json, JsonSerializer.Serialize(read));
            Assert.Equal(json, read.ToJson());
        }
    }

    [Fact]
    public void AShortListHasTheMemoryItNeeds()
    {
        for (int length = 0; length <= 16; length++)
        {
            Lists read = Lists.FromJson(JsonSerializer.Serialize(Create(length)))!;
            Assert.Equal(length, read.Numbers!.Capacity);
            Assert.Equal(length, read.Spots!.Capacity);
        }
    }

    [Fact]
    public void AnEmptyArrayIsTheSharedOne() =>
        Assert.Same(Array.Empty<int>(), Lists.FromJson("""{"NumberArray":[ ]}""")!.NumberArray);

    // What is wrong with one element is wrong at every place, and where it is found too.
    [Theory]
    [InlineData("x", 0)]
    [InlineData("1 2", 2)]
    [InlineData("", 0)]
    [InlineData("1}", 1)]
    [InlineData("99999999999", 0)]
    public void AWrongElementIsFoundAtEveryPlace(string element, int offset)
    {
        foreach (string member in (string[])["Numbers", "NumberArray"])
        {
            for (int place = 0; place < Longest; place++)
            {
                string start = $"{{\"{member}\":[{string.Concat(Enumerable.Repeat("1,", place))}";
                string json = $"{start}{element},1]}}";
                Assert.False(JsonExtensions.TryFromJson<Lists>(System.Text.Encoding.UTF8.GetBytes(json), out Lists? read, out _, out int position));
                Assert.Null(read);
                Assert.Equal(start.Length + offset, position);
                Assert.ThrowsAny<JsonException>(() => JsonSerializer.Deserialize<Lists>(json));
                Assert.Throws<JsonException>(() => Lists.FromJson($"{start}1,]}}"));
                Assert.Throws<JsonException>(() => Lists.FromJson($"{start}1"));
            }
        }
    }

    private static Lists Create(int length) => new()
    {
        Numbers = [.. Enumerable.Range(0, length)],
        Texts = [.. Enumerable.Range(0, length).Select(Text)],
        Spots = [.. Enumerable.Range(0, length).Select(CreateMark)],
        Wides = [.. Enumerable.Range(0, length).Select(CreateWide)],
        Gaps = [.. Enumerable.Range(0, length).Select(static i => i % 3 == 0 ? (double?)null : i / 4.0)],
        Nested = [.. Enumerable.Range(0, length).Select(static i => Enumerable.Range(i, i % 20).ToList())],
        NumberArray = [.. Enumerable.Range(0, length)],
        TextArray = [.. Enumerable.Range(0, length).Select(Text)],
        SpotArray = [.. Enumerable.Range(0, length).Select(CreateMark)],
        WideArray = [.. Enumerable.Range(0, length).Select(CreateWide)],
        Inner = [.. Enumerable.Range(0, length).Select(static i => i % 2 == 0 ? null : new Lists { Numbers = [.. Enumerable.Range(0, i)] })],
    };

    private static string? Text(int number) => number % 5 == 4 ? null : $"text {number}";

    private static Mark CreateMark(int number) => new(number, Text(number));

    private static Wide CreateWide(int number) => new(number, number + 0.5m, -number, Text(number), "e", null);
}
