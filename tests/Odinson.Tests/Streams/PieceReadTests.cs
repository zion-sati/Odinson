using System.Text;
using System.Text.Json;
using Odinson.Documents;
using Odinson.Tests.Generation;

namespace Odinson.Tests.Streams;

// A document that is larger than its buffer is read in pieces. With a small buffer that is any document, and with one of each
// length the pieces end at each byte. What today's reader makes of the whole document is always right.
public sealed class PieceReadTests
{
    private const string Mixed = """
        {"Numbers":[1,-22, 333 ,4444],"Names":["a","b\"]},[{","",null,"\\"],
          "Lines":[{"Text":"first","Places":[{"X":1,"Y":2},{"X":3}]}, null ,{},{"Text":"long long long long long","Places":[]}],
        "ByName":{"one":{"Text":"1"},"t\u0077o":null,"one":{"Text":"again"},"":{"Places":[{"Y":9}]}},"ByNumber":{"1":[1,2,3],"-2":[],"3":null},
        "Set":[1,1,2,3,2],"Nested":[[1],[2,3,4,5,6,7,8,9],[],null],"Inner":{"Count":5,"Inner":{"Count":6,"Numbers":[7,8]},"Names":["x"]},"Unknown":{"a":[1,{"b":2}]},
        "Count":7,"Place":{"X":5,"Y":6},"MaybePlace":{"X":7},"Places":[{"X":8},{"Y":9}],"Count":8 }
        """;

    private static readonly string[] s_mixed =
    [
        Mixed + " ", Mixed.ReplaceLineEndings("\n"), Mixed.ReplaceLineEndings("\r\n"), "{}", " { } ", "null", "", "  ", "[]", "1", "{\"Lines\":[,1]}", "{\"Lines\":[{},]}", "{\"Lines\":[{} {}]}",
        "{\"Lines\":[{\"Text\":\"abcdefgh\"}}", "{\"Numbers\":[1,2,]}", "{\"Numbers\":[,]}", "{\"Numbers\":[1,,2]}", "{\"Numbers\":[1 2]}", "{\"Numbers\":[1,2}", "{\"Numbers\":[1,2]]", "{,\"Count\":1}",
        "{\"Count\":1,}", "{\"Count\":1 \"Count\":2}", "{\"Count\":1}x", "{\"Count\":1} {}", "{\"Numbers\":[1],,\"Count\":1}", "{\"Inner\":{\"Numbers\":[1,2,3]},}", "{\"Inner\":{\"Numbers\":[1,2,3]} ]",
        "{\"Inner\":{\"Numbers\":[1,2,3]}\n, \"Count\":\"x\"}", "{\"Nested\":[[1,2,3],[4,5,6],[7,8.5]]}", "{\"ByName\":{\"a b\":{\"Places\":[{\"X\":1},{\"X\":\"no\"}]}}}", "{\"ByNumber\":{\"1\":[1],\"x\":[2]}}",
        "{\"Names\":[\"a\",\"b\\q\"]}", "{\"Names\":[\"a\",\"b\u0001\"]}", "\uFEFF{\"Numbers\":[1,2]}", "\uFEFF{\"Numbers\":[1,2.5]}", "{\"Inner\":[1,2,3,4,5,6]}", "{\"Numbers\":{\"a\":1}}", "{\"Inner\":\"text text text\"}",
    ];

    [Fact]
    public void APieceCanEndAtEachByte()
    {
        foreach (string json in s_mixed)
            SameAtEachSize<Pieced>(Encoding.UTF8.GetBytes(json));
    }

    // Long text that is no collection goes past without waiting for its end. The lengths put the next comma at each place of the
    // 64 bytes that are looked at together.
    [Fact]
    public void LongTextCanBeAnywhere()
    {
        for (int length = 130; length < 196; length++)
        {
            string text = new('x', length);
            string gap = new(' ', length);
            string[] documents =
            [
                $$"""{"Count":1,"Unknown":"{{text}}","Numbers":[1,2,3],"Names":["a","{{text}}\"{{text}}","b"],"Count":2}""",
                $$"""{"Count":1,{{gap}}"Numbers":[1,2,3],{{gap}}"Count":2{{gap}},"Set":[4,5]{{gap}}}""",
                $$"""{"Unknown":["{{text}}",{"Numbers":[1,{{gap}}2]}],"Numbers":[1,2,3],"Inner":{"Unknown":"{{text}}\","Set":[7,8]},"Count":"{{text}}"}""",
                $$"""{"Unknown":"{{text}}" , ,"Numbers":[1,2,3]}""",
            ];
            foreach (string json in documents)
                Same<Pieced>(Encoding.UTF8.GetBytes(json), [65, 66, 80, 100, 128, 129, 150, 200, 300]);
        }
    }

    // The elements of a large one go into it at once. One of the same type inside an element is another.
    [Theory]
    [InlineData("""{"ByName":{"a":{"ByName":{"b":{"Id":1},"c":{"ByName":{}}}},"d":{"Id":2,"ByName":{"a":{"Id":3}}},"e":null,"a":{"ByName":{"f":null}}},"Id":4}""")]
    [InlineData("""{"ByName":{},"Id":4,"ByName":{"a":{"ByName":{"b":{"Id":"x"}}}}}""")]
    public void ADictionaryCanStandInOneOfItsType(string json) => SameAtEachSize<PiecedTree>(Encoding.UTF8.GetBytes(json));

    // A piece begins as deep as its collection stands.
    [Theory]
    [InlineData(62)]
    [InlineData(63)]
    [InlineData(64)]
    [InlineData(65)]
    public void NestingIsCountedFromTheDocumentsStart(int depth)
    {
        string inner = string.Concat(Enumerable.Repeat("{\"Inner\":", depth - 1));
        string closed = new('}', depth - 1);
        Same<Pieced>(Encoding.UTF8.GetBytes(inner + """{"Count":1,"Numbers":[1,2,3],"Set":[]}""" + closed), [2, 16, 40, 64, 300]);
        string unknown = new string('[', depth - 2) + new string(']', depth - 2);
        Same<Pieced>(Encoding.UTF8.GetBytes($$"""{"Lines":[{"Text":"a"},{"x":{{unknown}}},{"Text":"b"}]}"""), [2, 16, 40, 64, 300]);
    }

    // As text these would have no wrong bytes any more.
    [Fact]
    public void WrongTextIsInItsPlace()
    {
        foreach (string json in (string[])["{\"Names\":[\"a\", \"b\", \"c?\"]}", "{\"ByName\":{\"a\":null, \"b\":null, \"c?\":null}}", "{\"ByName\":{\"a\":null, \"b\":{\"Text\": \"?\"}}}"])
        {
            byte[] bytes = Encoding.UTF8.GetBytes(json);
            bytes[json.IndexOf('?', StringComparison.Ordinal)] = 0xFF;
            SameAtEachSize<Pieced>(bytes);
        }
    }

    [Fact]
    public void ADocumentCanEndAtEachByte()
    {
        byte[] json = Encoding.UTF8.GetBytes(Mixed);
        for (int length = 0; length < json.Length; length++)
            Same<Pieced>(json[..length], [2, 7, 40, 150]);
    }

    [Fact]
    public void EachByteCanBeWrong()
    {
        byte[] json = Encoding.UTF8.GetBytes(Mixed);
        foreach (byte wrong in "\"0x,}]{[:\\ \n"u8)
        {
            for (int i = 0; i < json.Length; i++)
            {
                byte[] damaged = [.. json];
                damaged[i] = wrong;
                Same<Pieced>(damaged, [3, 20, 90]);
            }
        }
    }

    [Theory]
    [InlineData("""{"Id":"a","Lines":[{"Sku":"x","Quantity":1},{"Sku":"y","Quantity":2,"Price":3.5,"Color":2}],"Id":"b"}""")]
    [InlineData("""{"Lines":[{"Sku":"x"}]}""")]
    [InlineData("""{"Lines":[{"Sku":"x","Quantity":1e3}],"Id":"b"}""")]
    public void ConstructorsGetTheirValues(string json) => SameAtEachSize<Order>(Encoding.UTF8.GetBytes(json));

    [Theory]
    [InlineData("""{"Id":1,"Values":[1,2,3],"Names":["a"],"Extra":[1,2,3],"More":{"a":[1]},"Extra":5}""")]
    [InlineData("""{"Values":[1,2,3],"Extra":[1,2,3]}""")]
    [InlineData("""{"Id":1,"Inner":{"Values":[1,2,3]}}""")]
    [InlineData("""{"Id":1,"Inner":{"Id":5,"Values":[1,2,3],"x":1},"Values":null}""")]
    public void RequiredAndUnknownMembersAreAsBefore(string json) => SameAtEachSize<PiecedStrictly>(Encoding.UTF8.GetBytes(json));

    [Theory]
    [InlineData("""{"Text":"abc","Items":[{"$type":"a","A":[1,2,3]},{"B":[4,5,6],"$type":"b"},{"$type":"c"}]}""")]
    [InlineData("""{"Items":[{"B":[4,5,6],"$type":"b"},{"$type":"a","A":[1,2,3],"$type":"b"}]}""")]
    public void TheTypeCanStandAnywhere(string json) => SameAtEachSize<PiecedList>(Encoding.UTF8.GetBytes(json));

    // A converter stops at once, and it only knows its place in what it reads.
    [Theory]
    [InlineData("""{"Numbers":[1,2,3],"Text":"abc"}""")]
    [InlineData("{\"Text\":\"abc\",\n \"Numbers\":[1,2,3],\n \"Text\":12}")]
    [InlineData("{\"Numbers\":[1,2,3],\n\n  \"Text\":tru}")]
    [InlineData("{\"Numbers\":[1,2,3],\"Text\":\"a")]
    public void ErrorsOfConvertersAreInTheirPlace(string json) => SameAtEachSize<PartedWithConverter>(Encoding.UTF8.GetBytes(json));

    [Theory]
    [InlineData("{\"Texts\":[\"a\",\n\"b\",12,\"c\"]}")]
    [InlineData("{\"Texts\":[\"a\",\"b\",\"c\\x\"]}")]
    [InlineData("{\"Texts\":[],\"ByName\":{\"a\":\"b\", \"c\":\"d\",\n\"e\":[1]}}")]
    [InlineData("{\"Texts\":[\"a\",\"b\",\"c")]
    public void ErrorsOfElementsConvertersAreInTheirPlace(string json) => SameAtEachSize<PartedWithConverters>(Encoding.UTF8.GetBytes(json));

    // The reader comes to the first one first, whatever it is.
    [Theory]
    [InlineData("""{"Count":"x","Numbers":[1,2,"y"]}""")]
    [InlineData("""{"Count":1,"Numbers":[1,2,"y"],"Count":"x"}""")]
    [InlineData("""{"Count":"x","Strict":[{"Size":1},{"Size":-1}]}""")]
    [InlineData("""{"Count":1,"Strict":[{"Size":1},{"Size":-1}],"Count":"x"}""")]
    public void TheFirstErrorCounts(string json) => SameAtEachSize<PiecedWithErrors>(Encoding.UTF8.GetBytes(json));

    // A thread keeps what it reads with. This stream needs it while it is in use.
    [Fact]
    public void AStreamCanReadADocumentItself()
    {
        int inner = 0;
        using var stream = new ReadingStream("""{"Count":5,"Numbers":[1,2]}"""u8.ToArray(), () => inner += Pieced.FromJson(new MemoryStream("""{"Count":3}"""u8.ToArray()))!.Count);
        Pieced outer = Pieced.FromJson(stream)!;

        Assert.Equal((5, 2), (outer.Count, outer.Numbers!.Count));
        Assert.True(inner > 0 && inner % 3 == 0);
    }

    private sealed class ReadingStream(byte[] json, Action onRead) : MemoryStream(json)
    {
        public override int Read(Span<byte> buffer)
        {
            onRead();
            return base.Read(buffer[..Math.Min(buffer.Length, 7)]);
        }
    }

    [Fact]
    public void AListedTypeIsReadInPiecesToo()
    {
        string json = $$"""{"Items":[{{string.Join(',', Enumerable.Repeat("12345", 300_000))}}],"Next":4}""";
        Page<int> read = Page<int>.FromJson(new MemoryStream(Encoding.UTF8.GetBytes(json)))!;

        Assert.Equal((300_000, 4), (read.Items!.Length, read.Next));
        Assert.Equal(json, JsonSerializer.Serialize(new { read.Items, read.Next }));
    }

    [Theory]
    [InlineData(62)]
    [InlineData(63)]
    [InlineData(64)]
    [InlineData(65)]
    public void TheDepthIsCountedThroughAllPieces(int depth)
    {
        string json = "{\"Count\":1}";
        for (int i = 1; i < depth; i++)
            json = $"{{\"Inner\":{json},\"Count\":{i}}}";

        Same<Pieced>(Encoding.UTF8.GetBytes(json), [2, 9, 30, 100, 400]);
    }

    private static void SameAtEachSize<T>(byte[] json)
        where T : IJson<T> => Same<T>(json, Enumerable.Range(2, json.Length + 1));

    private static void Same<T>(byte[] json, IEnumerable<int> sizes)
        where T : IJson<T>
    {
        string expected = Outcome(() => JsonSource.Read<T>(new System.Buffers.ReadOnlySequence<byte>(json.AsMemory(ByteOrderMark.LengthIn(json)))));
        foreach (int size in sizes)
        {
            foreach (int chunk in (int[])[1, 5, 1000])
            {
                string actual = Outcome(() => Read<T>(json, chunk, size));
                Assert.True(expected == actual, $"{Encoding.UTF8.GetString(json)}\nbuffer   {size}, {chunk} at a time\nexpected {expected}\nactual   {actual}");
            }
        }
    }

    private static T? Read<T>(byte[] json, int chunk, int size)
        where T : IJson<T>
    {
        var input = new PieceInput(T.StartPieces()!, size, [], json.Length * (size % 3) / 2);
        int position = 0;
        while (position < json.Length && input.GetFree() is { IsEmpty: false } free)
        {
            int count = Math.Min(Math.Min(chunk, free.Length), json.Length - position);
            json.AsSpan(position, count).CopyTo(free.Span);
            input.Fill(count);
            position += count;
        }

        JsonReader reader = input.Finish();
        T? value = JsonSource.ReadValue<T>(ref reader);
        reader.ExpectEnd();
        input.Check(reader);
        reader.ThrowIfFailed();
        return value;
    }

    private static string Outcome<T>(Func<T?> read)
        where T : IJson<T>
    {
        try
        {
            return read() is { } value ? JsonTarget.ToText(value) : "null";
        }
        catch (JsonException error)
        {
            return $"{error.Message} {error.Path} {error.LineNumber} {error.BytePositionInLine}";
        }
        catch (ArgumentException error)
        {
            return error.Message;
        }
    }
}
