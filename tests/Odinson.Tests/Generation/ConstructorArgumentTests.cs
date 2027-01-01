using System.Text.Json;

namespace Odinson.Tests.Generation;

// Which value each parameter of a constructor gets.
public sealed class ConstructorArgumentTests
{
    [Theory]
    [InlineData("{}")]
    [InlineData("""{"Name":"a"}""")]
    [InlineData("""{"Count":5}""")]
    [InlineData("""{"Size":6}""")]
    [InlineData("""{"Name":"a","Count":5,"Size":6}""")]
    [InlineData("""{"Size":6,"Count":5,"Name":"a"}""")]
    public void TheyAreAsInSystemTextJson(string json)
    {
        Assert.Equal(JsonSerializer.Deserialize<LastArgument>(json), LastArgument.FromJson(json));
        Assert.Equal(JsonSerializer.Deserialize<FirstArgument>(json), FirstArgument.FromJson(json));
        Assert.Equal(JsonSerializer.Deserialize<MiddleArgument>(json), MiddleArgument.FromJson(json));
        Assert.Equal(JsonSerializer.Deserialize<LastReadArgument>(json), LastReadArgument.FromJson(json));
        Assert.Equal(JsonSerializer.Deserialize<FirstReadArgument>(json), FirstReadArgument.FromJson(json));
        Assert.Equal(JsonSerializer.Deserialize<MiddleReadArgument>(json), MiddleReadArgument.FromJson(json));
        Assert.Equal(JsonSerializer.Deserialize<PlainArguments>(json), PlainArguments.FromJson(json));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"class":"y"}""")]
    [InlineData("""{"Text":"t","Letter":"l","Day":1,"Maybe":1,"Nothing":2,"Number":3,"Time":"00:00:01","class":"y","event":false}""")]
    public void OnesWithDefaultValuesKeepThem(string json)
    {
        ManyArguments expected = JsonSerializer.Deserialize<ManyArguments>(json)!;

        Assert.Equal(expected, ManyArguments.FromJson(json));
        Assert.Equal(("a\"b", 'c', DayOfWeek.Friday, 5L, null, 1.5, TimeSpan.Zero, true),
            (expected.Text, expected.Letter, expected.Day, expected.Maybe, expected.Nothing, expected.Number, expected.Time, expected.@event));
    }

    [Fact]
    public void TheCallMeansTheChosenConstructor()
    {
        const string Json = """{"Name":"a","Note":"b","Count":5}""";

        Assert.Equal("long a  3", TwoConstructors.FromJson(Json)!.Used);
        Assert.Equal(JsonSerializer.Deserialize<TwoConstructors>(Json)!.Used, TwoConstructors.FromJson(Json)!.Used);

        const string NullableJson = """{"Name":"a","Flag":false,"Letter":"z"}""";
        Assert.Equal("nullable a True", NullableFlagConstructors.FromJson(NullableJson)!.Used);
        Assert.Equal(JsonSerializer.Deserialize<NullableFlagConstructors>(NullableJson)!.Used, NullableFlagConstructors.FromJson(NullableJson)!.Used);
        Assert.Equal("nullable a x", NullableLetterConstructors.FromJson(NullableJson)!.Used);
        Assert.Equal(JsonSerializer.Deserialize<NullableLetterConstructors>(NullableJson)!.Used, NullableLetterConstructors.FromJson(NullableJson)!.Used);
    }
}
