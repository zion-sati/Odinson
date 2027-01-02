using System.Text;
using System.Text.Json;
using Odinson.Documents;
using Odinson.Formats;

namespace Odinson.Tests.Generation;

// Names that are found whatever their case, as System.Text.Json finds them with the same option.
public sealed class NameCaseTests
{
    private const string Whole = """
        {"A":1,"Id":2,"Kind":3,"Size":"x","Name_1":4,"Zebra":5,"@[{`z":6,"TheLongestName":7,"Numbers":[1,2],"Inner":{"Id":8,"Kind":9}}
        """;

    private static readonly JsonSerializerOptions s_anyCase = new() { PropertyNameCaseInsensitive = true };

    [Fact]
    public void EachNameIsFoundInEachCase()
    {
        string indented = JsonSerializer.Serialize(JsonDocument.Parse(Whole), new JsonSerializerOptions { WriteIndented = true });
        foreach (string json in (string[])[Whole, indented, indented.ReplaceLineEndings("\r\n")])
        {
            Same<AnyCase>(json);
            Same<AnyCase>(ChangeNames(json, static name => name.ToUpperInvariant()));
            Same<AnyCase>(ChangeNames(json, static name => name.ToLowerInvariant()));
            Same<AnyCase>(ChangeNames(json, static name => string.Concat(name.Select(static (letter, i) => i % 2 == 0 ? char.ToLowerInvariant(letter) : char.ToUpperInvariant(letter)))));
            Same<AnyCase>(ChangeNames(json, static name => $"\\u{(int)name[0]:x4}{name[1..].ToUpperInvariant()}"));
        }

        Assert.Equal(7, AnyCase.FromJson(Whole.ToUpperInvariant())!.TheLongestName);
    }

    // Also the signs that differ from others by the same bit as the two cases of a letter.
    [Fact]
    public void NoOtherCharacterPassesForALetter()
    {
        byte[] json = Encoding.UTF8.GetBytes(Whole);
        for (int i = 0; i < json.Length; i++)
        {
            byte whole = json[i];
            for (int bit = 1; bit < 256; bit <<= 1)
            {
                json[i] = (byte)(whole ^ bit);
                Same<AnyCase>(json);
            }

            json[i] = whole;
        }
    }

    [Fact]
    public void EveryByteIsComparedAtEveryLength()
    {
        const string Letters = "az{`@[AZ_09-kKsSiI .,:\"xyzabcdefgh";
        for (int length = 0; length <= Letters.Length; length++)
        {
            string text = Letters[..length];
            byte[] wanted = Encoding.UTF8.GetBytes(text);
            byte[] name = Encoding.UTF8.GetBytes(text.ToUpperInvariant());
            Assert.True(JsonNames.MatchInAnyCase(name, wanted));
            Assert.False(JsonNames.MatchInAnyCase([.. name, (byte)'a'], wanted));
            for (int i = 0; i < length; i++)
            {
                byte whole = name[i];
                for (int other = 0; other < 256; other++)
                {
                    name[i] = (byte)other;
                    bool isSame = other < 128 && string.Equals(Encoding.ASCII.GetString(name), text, StringComparison.OrdinalIgnoreCase);
                    Assert.Equal(isSame, JsonNames.MatchInAnyCase(name, wanted));
                }

                name[i] = whole;
            }
        }
    }

    [Theory]
    [InlineData("GRÖßE")]
    [InlineData("größe")]
    [InlineData("gr\\u00d6ße")]
    [InlineData("GRÖẞE")]
    [InlineData("Σ")]
    [InlineData("σ")]
    [InlineData("ς")]
    [InlineData("\u2C7E")]
    [InlineData("\u023F")]
    [InlineData("\U00010400X")]
    [InlineData("\U00010428x")]
    [InlineData("\\uD801\\uDC28x")]
    [InlineData("\u0131D")]
    [InlineData("ID")]
    [InlineData("id")]
    [InlineData("\u0130D")]
    [InlineData("\u017FUM")]
    [InlineData("SUM")]
    [InlineData("sum")]
    [InlineData("\u212AELVIN")]
    [InlineData("kelvin")]
    [InlineData("KELVIN")]
    [InlineData("\u212Aind")]
    [InlineData("KIND")]
    [InlineData("k\u0131nd")]
    [InlineData("K\u0130ND")]
    public void LettersOfAllLanguagesFollowTheReference(string name)
    {
        Same<AnyCaseLetters>($$"""{"{{name}}":1}""");
        Same<AnyCaseLetters>($$"""{"{{name}}":1,"other":[2],"{{name}}":3, "KIND":4}""");
    }

    [Theory]
    [InlineData("""{"é":1}""")]
    [InlineData("""{"É":1}""")]
    [InlineData("""{"e":1,"É":2}""")]
    public void ATypeCanHaveNoNameInAscii(string json) => Same<AnyCaseOneLetter>(json);

    [Fact]
    public void ANameWithInvalidTextIsNoMatch()
    {
        Assert.Equal(0, AnyCaseLetters.FromJson([.. "{\"gr"u8, 0xC3, .. "\u00DFe\":1}"u8])!.Size);
        Assert.False(JsonNames.MatchInAnyCase([0xC3], "\uFFFD"));
    }

    [Fact]
    public void ALongNameIsFoundToo()
    {
        foreach (int length in (int[])[127, 128, 129, 1000])
        {
            string name = new('é', length);
            Assert.True(JsonNames.MatchInAnyCase(Encoding.UTF8.GetBytes(name.ToUpperInvariant()), name));
            Assert.False(JsonNames.MatchInAnyCase(Encoding.UTF8.GetBytes(name[1..]), name));
            Assert.False(JsonNames.MatchInAnyCase(Encoding.UTF8.GetBytes(name + "é"), name));
        }
    }

    // \N and \U are no escapes.
    [Theory]
    [InlineData("""{"a\n":1,"x\u002B":2,"\\n":3}""")]
    [InlineData("""{"A\n":1,"X\u002b":2,"\\N":3}""")]
    [InlineData("""{"a\N":1}""")]
    [InlineData("""{"a\n":1,"x\U002B":2}""")]
    [InlineData("""{"a\n":1,"x+":2,"\\N":3}""")]
    public void EscapesKeepTheirCase(string json) => Same<AnyCaseEscapes>(json);

    [Theory]
    [InlineData("""{"ID":1,"NAME":"x","MORE":3}""")]
    [InlineData("""{"more":3,"name":"x","id":1}""")]
    [InlineData("""{"iD":1,"name":"a","NAME":"b"}""")]
    [InlineData("""{"id":1}""")]
    [InlineData("{}")]
    public void ConstructorsAndRequiredMembersFollowTheReference(string json)
    {
        Same<AnyCaseConstructor>(json);
        Same<AnyCaseRequired>(json);
    }

    [Fact]
    public void UnknownNamesAreKeptAsTheyAre()
    {
        AnyCaseExtra read = AnyCaseExtra.FromJson("""{"ID":1,"id":2,"Other":3,"OTHER":4,"ignored":5,"rest":6}""")!;

        Assert.Equal((2, 0), (read.Id, read.Ignored));
        Assert.Equal(["Other 3", "OTHER 4", "rest 6"], read.Rest!.Select(static member => $"{member.Key} {member.Value.ToJson()}"));
    }

    [Theory]
    [InlineData("""{"ID":1,"IGNORED":2}""")]
    [InlineData("""{"readonly":1,"iD":3}""")]
    [InlineData("""{"ID":1,"what":2}""")]
    public void KnownNamesAreNotRejected(string json) => Same<AnyCaseStrict>(json);

    // The name that says the type is exact, and so a member may have it in another case.
    [Theory]
    [InlineData("""{"kind":"derived","Kind":"x","ID":1}""")]
    [InlineData("""{"kind":"derived","KIND":"x","id":1}""")]
    [InlineData("""{"KIND":"derived","ID":1}""")]
    [InlineData("""{"Kind":"derived","Id":1}""")]
    [InlineData("""{"kind":"DERIVED"}""")]
    public void TheNameOfTheTypeIsExact(string json)
    {
        Same<AnyCaseBase>(json);
        Same<AnyCaseDerived>(json);
    }

    [Fact]
    public void AListedTypeCanHaveIt() => Assert.Equal(2, AnyCasePage<int>.FromJson("""{"ITEM":1,"COUNT":2}""")!.Count);

    [Fact]
    public void NamesAreWrittenAsBefore() => Judge.Write(new AnyCase { Id = 1, Size = "x" }, s_anyCase);

    [Theory]
    [InlineData("""{"a":1,"id":"x"}""", "$.id")]
    [InlineData("""{"INNER":{"KIND":1.5}}""", "$.INNER.KIND")]
    public void AnErrorShowsTheNameOfTheDocument(string json, string path)
    {
        Assert.Equal(path, Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<AnyCase>(json, s_anyCase)).Path);
        Assert.Equal(path, Assert.ThrowsAny<JsonException>(() => AnyCase.FromJson(json)).Path);
    }

    [Theory]
    [InlineData("public int Ab { get; set; } public int AB { get; set; }", "Ab' and 'AB")]
    [InlineData("public int Ab { get; set; } public int AB => 1;", "Ab' and 'AB")]
    [InlineData("""[JsonPropertyName("é")] public int A { get; set; } [JsonPropertyName("É")] public int B { get; set; }""", "é' and 'É")]
    public void NamesThatDifferOnlyInCaseAreAnError(string members, string names)
    {
        Assert.Equal([$"ODIN007 Two members of 'A' have the JSON name '{names}'"], new Compiled($"[Json(PropertyNameCaseInsensitive = true)] partial class A {{ {members} }}").Diagnostics);
        Assert.DoesNotContain(new Compiled($"[Json] partial class A {{ {members} }}").Diagnostics, static diagnostic => diagnostic.StartsWith("ODIN007", StringComparison.Ordinal));
    }

    [Fact]
    public void AnIgnoredMemberIsInNoOnesWay()
    {
        var compiled = new Compiled("[Json(PropertyNameCaseInsensitive = true)] partial class A { [JsonIgnore] public int AB { get; set; } public int Ab { get; set; } }");

        Assert.Empty(compiled.Diagnostics);
        Assert.Empty(compiled.Problems);
    }

    [Fact]
    public void ATypeWithoutItHasNothingOfIt()
    {
        const string Members = "partial class A { public int Id { get; set; } public string? Größe { get; set; } public List<A>? Inner { get; set; } }";

        string source = SourceOf($"[Json] {Members}");

        Assert.Equal(source, SourceOf($"[Json(PropertyNameCaseInsensitive = false)] {Members}"));
        Assert.DoesNotContain("AnyCase", source);
        Assert.Contains("AnyCase", SourceOf($"[Json(PropertyNameCaseInsensitive = true)] {Members}"));
    }

    private static string SourceOf(string program) => string.Join('\n', new Compiled(program).Result.GeneratedSources.Select(static source => source.SourceText.ToString()));

    private static string ChangeNames(string json, Func<string, string> change) =>
        System.Text.RegularExpressions.Regex.Replace(json, "\"([^\"]+)\":", match => $"\"{change(match.Groups[1].Value)}\":");

    private static void Same<T>(string json)
        where T : IJson<T> => Same<T>(Encoding.UTF8.GetBytes(json));

    private static void Same<T>(byte[] json)
        where T : IJson<T>
    {
        string expected = Try(() => JsonSerializer.Deserialize<T>(json, s_anyCase));
        string actual = Try(() => JsonSource.Read<T>(json.AsSpan()));
        Assert.True(expected == actual, $"{Encoding.Latin1.GetString(json)}\nexpected {expected}\nactual   {actual}");
    }

    private static string Try<T>(Func<T?> read)
    {
        try
        {
            return JsonSerializer.Serialize(read());
        }
        catch (Exception error) when (error is JsonException or ArgumentException)
        {
            return "an error";
        }
    }
}
