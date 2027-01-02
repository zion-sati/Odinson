using System.Text;
using System.Text.Json;
using Odinson.Tests.Generation;

namespace Odinson.Tests.Streams;

// Documents of more than a megabyte, which the stream methods read in pieces. The same bytes in an array are read as a whole,
// and the result or the error has to be the same. PieceReadTests has the same with pieces that end at each byte.
public sealed class LargeDocumentTests
{
    private const int Megabyte = 1024 * 1024;

    // Each of them is larger than a buffer. The line ends are for the errors' places.
    private static readonly string s_numbers = $"[{string.Join(",\n", Enumerable.Range(1_000_000, 150_000))}]";
    private static readonly string s_others = $"[{string.Join(", ", Enumerable.Range(5_000_000, 140_000))}]";
    private static readonly string s_map = $"{{{string.Join(",\n", Enumerable.Range(0, 100_000).Select(static number => $"\"key{number}\":{number}"))}}}";

    // Otherwise the last read would ask for all that is left.
    [Fact]
    public async Task ABufferIsNoLargerThanAMegabyte()
    {
        byte[] json = Encoding.UTF8.GetBytes($$"""{"Needed":{{s_numbers}},"Unknown":"{{new string('x', 3 * Megabyte)}}","Set":{{s_others}}}""");
        foreach (bool isAsync in (bool[])[false, true])
        {
            using var stream = new SplitStream(json, [], null);
            LargeShape? value = isAsync ? await LargeShape.FromJsonAsync(stream) : LargeShape.FromJson(stream);
            Assert.Equal((150_000, 140_000), (value?.Needed?.Count, value?.Set?.Count));
            Assert.InRange(stream.LargestRequest, Megabyte / 2, Megabyte);
        }
    }

    [Fact]
    public async Task OfAMemberThatComesTwiceTheLastOneCounts()
    {
        foreach (string other in (string[])[s_others, "[1,2]", "[]", "[ ]", "null"])
        {
            await Same($$"""{"Needed":[],"Set":{{s_numbers}},"Count":1,"Set":{{other}},"Count":2}""");
            await Same($$"""{"Needed":[],"Set":{{other}},"Count":1,"Set":{{s_numbers}},"Count":2}""");
            await Same($$"""{"Needed":[],"Made":{{s_numbers}},"Made":{{other}}}""");
            await Same($$"""{"Needed":{{other}},"Needed":{{s_numbers}},"Needed":{{other}}}""");
        }

        foreach (string other in (string[])["{}", "{ }", "null", """{"key1":5,"key1":6}"""])
        {
            await Same($$"""{"Needed":[],"Map":{{s_map}},"Map":{{other}}}""");
            await Same($$"""{"Needed":[],"Map":{{other}},"Map":{{s_map}}}""");
        }

        await Same($$$"""{"Needed":[],"Inner":{"Needed":[1],"Set":{{{s_numbers}}}},"Inner":{"Needed":[2]}}""");
        await Same($$$"""{"Needed":[],"Inner":{"Needed":[1]},"Inner":{"Needed":{{{s_numbers}}}}}""");
    }

    [Theory]
    [InlineData("Made")]
    [InlineData("Kept")]
    [InlineData("Needed")]
    [InlineData("Set")]
    [InlineData("Sum")]
    [InlineData("Unknown")]
    public async Task EachKindOfMemberCanBeLarge(string name)
    {
        await Same($$"""{"{{name}}":{{s_numbers}},"Needed":[1]}""");
        await Same($$"""{"Needed":[1],"Count":3,"{{name}}":{{s_numbers}}}""");

        // One that is required is missing if the large one is another.
        await Same($$"""{"Count":3,"{{name}}":{{s_numbers}}}""");
        await Same($$$"""{"Needed":[1],"Inner":{"Count":3,"{{{name}}}":{{{s_numbers}}}}}""");
    }

    [Fact]
    public async Task UnknownMembersCanBeLarge()
    {
        foreach (string unknown in (string[])[s_map, $"[{s_numbers},{{\"a\":{s_others}}}]", $"\"{new string('x', Megabyte)}\"", new string('1', Megabyte)])
        {
            await Same($$"""{"Needed":[1,2],"Unknown":{{unknown}},"Count":4}""");
            await Same($$"""{"Unknown":{{unknown}},"Needed":{{s_numbers}},"Count":4}""");

            // What is skipped is checked too.
            await Same($$"""{"Needed":[1,2],"Unknown":{{unknown[..^1]}}?,"Count":4}""");
        }
    }

    [Theory]
    [InlineData("""{"Needed":[],"Count":"x","Set":*,"Count":1}""")]
    [InlineData("""{"Needed":[],"Count":tru,"Set":*}""")]
    [InlineData("""{"Needed":[],"Count" 1,"Set":*}""")]
    [InlineData("""{"Needed":[1,"a"],"Set":*}""")]
    [InlineData("""{"Needed":[],"Set":*,"Count":"x"}""")]
    [InlineData("""{"Needed":[],"Set":* "Count":1}""")]
    [InlineData("""{"Needed":[],"Set":*,}""")]
    [InlineData("""{"Needed":[],"Set":*]""")]
    [InlineData("""{"Needed":[],"Set":*} x""")]
    [InlineData("""{"Needed":[],"Set":*,"Inner":{"Needed":[1,2,x]}}""")]
    [InlineData("""{"Needed":[],"Set":*,"Made":*,"Kept":[1,2.5]}""")]
    [InlineData("""{"Needed":[],"Map":*}""")]
    [InlineData("""{"Needed":*,"Inner":{"Count":1,"Set":*}}""")]
    public Task AnErrorCanBeBeforeOrAfterALargeCollection(string json) => Same(json.Replace("*", s_numbers, StringComparison.Ordinal));

    [Theory]
    [InlineData("\"x\"")]
    [InlineData("1.5")]
    [InlineData("")]
    [InlineData("01")]
    [InlineData("1 2")]
    [InlineData("{}")]
    [InlineData("99999999999")]
    public async Task AnErrorCanBeInALargeCollection(string wrong)
    {
        foreach (string number in (string[])["1000000", "1000001", "1064321", "1140000", "1149999"])
        {
            string numbers = s_numbers.Replace(number, wrong, StringComparison.Ordinal);
            await Same($$"""{"Needed":[],"Set":{{numbers}},"Count":1}""");
            await Same($$$"""{"Needed":{{{s_others}}},"Inner":{"Made":{{{numbers}}}}}""");
        }

        foreach (int number in (int[])[0, 1, 55_555, 99_999])
        {
            await Same($$"""{"Needed":[],"Map":{{s_map.Replace($":{number}", $":{wrong}", StringComparison.Ordinal)}}}""");
            await Same($$"""{"Needed":[],"Map":{{s_map.Replace($"\"key{number}\"", wrong, StringComparison.Ordinal)}}}""");
        }
    }

    [Fact]
    public async Task TheStreamCanEndEarly()
    {
        byte[] json = Encoding.UTF8.GetBytes($$$"""{"Needed":[1],"Set":{{{s_numbers}}},"Inner":{"Map":{{{s_map}}},"Count":12}}""");
        foreach (int length in (int[])[Megabyte - 1, Megabyte, Megabyte + 1, Megabyte + 5, s_numbers.Length + 19, s_numbers.Length + 20, s_numbers.Length + 21, s_numbers.Length + 30, 2 * Megabyte, json.Length - 14, json.Length - 2, json.Length - 1])
            await Same(json[..length]);
    }

    // A character of three bytes, and the same one without its end, at each place around the end of a buffer.
    [Fact]
    public async Task ACharacterCanBeSplit()
    {
        string names = string.Concat(Enumerable.Repeat("\"0123456789\",", Megabyte / 13));
        for (int shift = 0; shift < 20; shift++)
        {
            string start = $"{{\"Needed\":[],\"Names\":[{names}\"{new string('a', (Megabyte + shift - 10 - 24) % 13)}";
            byte[] json = Encoding.UTF8.GetBytes($"{start}€€\",\"b\"]}}");
            await Same(json, start.Length + 1, start.Length + 2, start.Length + 3, start.Length + 4);
            byte[] broken = [.. json.AsSpan(0, start.Length + 5), .. json.AsSpan(start.Length + 6)];
            await Same(broken, start.Length + 4, start.Length + 5);
        }
    }

    [Theory]
    [InlineData(63)]
    [InlineData(64)]
    [InlineData(65)]
    [InlineData(66)]
    public async Task NestingIsCountedFromTheDocumentsStart(int depth)
    {
        string inner = string.Concat(Enumerable.Repeat("""{"Needed":[],"Inner":""", depth - 1));
        await Same($$"""{{inner}}{"Needed":{{s_numbers}}}{{new string('}', depth - 1)}}""");
        await Same($$"""{"Unknown":[{{new string('[', depth - 2)}}{{new string(']', depth - 2)}}],"Needed":{{s_numbers}}}""");
    }

    [Fact]
    public async Task ReadingCanBeCanceledInTheMiddle()
    {
        byte[] json = Encoding.UTF8.GetBytes($$"""{"Needed":{{s_numbers}},"Set":{{s_others}}}""");
        foreach (int after in (int[])[10, Megabyte + 1, json.Length - 1000])
        {
            using var source = new CancellationTokenSource();
            using var stream = new SplitStream(json, [after], source.Cancel);
            await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await LargeShape.FromJsonAsync(stream, source.Token));
            Assert.Equal(after, stream.Position);
        }

        // What was kept for the next document is clean.
        await Same(json);
    }

    [Fact]
    public async Task WritingCanBeCanceledInTheMiddle()
    {
        LargeShape value = LargeShape.FromJson($$"""{"Needed":{{s_numbers}},"Set":{{s_others}}}""")!;
        using var source = new CancellationTokenSource();
        using var stream = new CancelingStream(source);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await value.WriteJsonAsync(stream, source.Token));
        Assert.InRange(stream.Length, 3 * 240 * 1024, 4 * 256 * 1024);

        using var whole = new MemoryStream();
        await value.WriteJsonAsync(whole, CancellationToken.None);
        Assert.Equal(value.ToJson(), Encoding.UTF8.GetString(whole.ToArray()));
    }

    private static Task Same(string json) => Same(Encoding.UTF8.GetBytes(json));

    private static async Task Same(byte[] json, params int[] splits)
    {
        string expected = await Outcome(() => new(LargeShape.FromJson(json)));
        string actual = await Outcome(() => new(LargeShape.FromJson(new SplitStream(json, splits, null))));
        Assert.True(expected == actual, Describe(json, expected, actual));
        actual = await Outcome(() => LargeShape.FromJsonAsync(new SplitStream(json, splits, null)));
        Assert.True(expected == actual, Describe(json, expected, actual));
    }

    private static string Describe(byte[] json, string expected, string actual) =>
        $"{Shorten(Encoding.UTF8.GetString(json))}\nexpected {Shorten(expected)}\nactual   {Shorten(actual)}";

    private static string Shorten(string text) => text.Length <= 400 ? text : $"{text[..200]} ... {text[^200..]}";

    private static async Task<string> Outcome(Func<ValueTask<LargeShape?>> read)
    {
        try
        {
            return (await read())?.ToJson() ?? "null";
        }
        catch (JsonException error)
        {
            return $"{error.Message} {error.Path} {error.LineNumber} {error.BytePositionInLine}";
        }
    }

    // A read never goes past one of the splits. Then it can call something, before the next one.
    private sealed class SplitStream(byte[] json, int[] splits, Action? atSplit) : MemoryStream(json)
    {
        public int LargestRequest { get; private set; }

        public override int Read(Span<byte> buffer)
        {
            LargestRequest = Math.Max(LargestRequest, buffer.Length);
            int count = buffer.Length;
            foreach (int split in splits)
            {
                if (split > Position)
                    count = (int)Math.Min(count, split - Position);
            }

            int read = base.Read(buffer[..count]);
            if (splits.Contains((int)Position))
                atSplit?.Invoke();
            return read;
        }

        // Never at once.
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            await Task.Yield();
            cancellationToken.ThrowIfCancellationRequested();
            return Read(buffer.Span);
        }
    }

    private sealed class CancelingStream(CancellationTokenSource source) : MemoryStream
    {
        private int _writes;

        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Write(buffer.Span);
            if (++_writes == 3)
                source.Cancel();
            return default;
        }
    }
}

// With each kind of member that a collection can be in.
[Json]
public sealed partial class LargeShape(int[]? made)
{
    public int[]? Made { get; } = made;
    public List<int>? Kept { get; init; } = [7];
    public required IReadOnlyList<int>? Needed { get; set; }
    public HashSet<int>? Set { get; set; }
    public Dictionary<string, int>? Map { get; set; }
    public List<string>? Names { get; set; }
    public LargeShape? Inner { get; set; }
    public int Count { get; set; }
    public int Sum => Count + (Needed?.Count ?? 0);
}
