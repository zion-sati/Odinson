using System.Text;
using System.Text.Json;

namespace Odinson.Tests.Reading;

// Members that nobody wants are passed over 64 bytes at a time. Here each of their forms stands at each distance from the start
// of such a step. System.Text.Json says what is right.
public sealed partial class MemberRowTests
{
    private const int Distances = 130;

    private static readonly string[] s_values =
    [
        "\"\"", "\"a\"", "\"http://example.com/images/themes/theme1/a-long-name-that-does-not-end-within-64-bytes.png\"", "\"\\\"\"", "\"\\\\\"", "\"\\x\"", "\"a\nb\"", "\"é\"",
        "0", "01", "-5", "1234567", "12345678", "1.5e3", "true", "false", "null", "nul", "{}", "[1,\"]\"]", "{\"Id\":3}", "",
    ];

    [Theory]
    [InlineData(",")]
    [InlineData(", ")]
    [InlineData(",\n    ")]
    [InlineData(",\n                    ")]
    [InlineData(",\n                              ")]
    [InlineData(",\n                               ")]
    [InlineData(",\n                                ")]
    [InlineData(",\n                    \v")]
    [InlineData(",\n                    \f  ")]
    [InlineData(",\r\n\t")]
    [InlineData(" , ")]
    [InlineData("")]
    [InlineData(",,")]
    [InlineData(",\v")]
    public void AMemberIsPassedOverAtEachDistance(string between)
    {
        for (int distance = 0; distance < Distances; distance++)
        {
            foreach (string value in s_values)
                ReadLikeSystemTextJson($$"""{"first":"{{new string('x', distance)}}","some":{{value}}{{between}}"other":1,"Id":7,"Text":"t"}""");
        }
    }

    [Theory]
    [InlineData(":")]
    [InlineData(": ")]
    [InlineData(" :\n ")]
    [InlineData("")]
    [InlineData("::")]
    public void AColonIsFoundAtEachDistance(string colon)
    {
        for (int distance = 0; distance < Distances; distance++)
            ReadLikeSystemTextJson($$"""{"first":1,"{{new string('x', distance)}}"{{colon}}"v","other":{"a":[]},"Id":7}""");
    }

    [Fact]
    public void ADocumentMayEndAnywhere()
    {
        byte[] json = Encoding.UTF8.GetBytes("""{"a":1, "b":"two", "c":{"d":[3]}, "the next one is long":"more than 64 bytes, so that it stands in two steps at least", "Id":4, "e":5}""");
        Assert.Equal(4, Wanted.FromJson(json)!.Id);
        for (int length = 0; length < json.Length; length++)
            Assert.False(Wanted.TryFromJson(json.AsSpan(0, length), out _));
    }

    private static void ReadLikeSystemTextJson(string json)
    {
        string? expected;
        try
        {
            expected = JsonSerializer.Serialize(JsonSerializer.Deserialize<Wanted>(json));
        }
        catch (JsonException)
        {
            expected = null;
        }

        string? actual = Wanted.TryFromJson(json, out Wanted? value) ? value!.ToJson() : null;
        Assert.True(expected == actual, $"{json}: expected {expected ?? "an error"}, got {actual ?? "an error"}");
    }

    [Json]
    public sealed partial class Wanted
    {
        public int Id { get; set; }

        public string? Text { get; set; }
    }
}
