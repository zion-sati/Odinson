using System.Text;
using System.Text.Json;
using Odinson.Documents;
using Odinson.Tests.Generation;

namespace Odinson.Tests.Streams;

// A large document is sent a part at a time. With a small part that is any document, and with each size the parts end after each
// value. The bytes are always those of the document as a whole.
public sealed class PartWriteTests
{
    private const string Mixed = """
        {"Count":7,"Numbers":[1,-22,333,4444],"Names":["a","b\"",null],"Lines":[{"Text":"first","Places":[{"X":1,"Y":2},{"X":3,"Y":0}]},null,{},{"Text":"long long long long","Places":[]}],
        "ByName":{"one":{"Text":"1"},"two\"":null,"":{"Places":[{"Y":9}]}},"ByNumber":{"1":[1,2,3],"-2":[],"3":null},"Set":[1,2,3],"Nested":[[1],[2,3,4,5,6,7,8,9],[],null],
        "Inner":{"Count":5,"Inner":{"Count":6,"Numbers":[7,8]},"Names":["x"]},"Place":{"X":5,"Y":6},"MaybePlace":{"X":7},"Places":[{"X":8},null,{"Y":9}]}
        """;

    // More than is written as a whole.
    private static readonly List<int> s_many = [.. Enumerable.Range(1_000_000, 200_000)];

    [Fact]
    public async Task APartCanEndAfterEachValue()
    {
        await SameAtEachSize(Pieced.FromJson(Mixed)!);
        await SameAtEachSize(new Pieced());
        await SameAtEachSize(new PiecedLine { Places = [default] });
    }

    [Theory]
    [InlineData("""{"Value":0}""")]
    [InlineData("""{"Count":1,"Value":2,"Lines":[]}""")]
    [InlineData("""{"Place":{"X":1},"Inner":{"Numbers":[],"Value":1.5},"ByNumber":{"1":null,"2":{"Y":1}},"Value":0,"other":[1,{"a":2}],"more":null}""")]
    [InlineData("""{"Numbers":[1,2],"Inner":{"Inner":{"Inner":{"x":1}}},"Lines":[{"Text":"a"},{"Places":[{"X":1}]}]}""")]
    public Task MembersCanBeLeftOut(string json) => SameAtEachSize(Parted.FromJson(json)!);

    [Fact]
    public Task TextIsEscapedAsTheTypeSays() => SameAtEachSize(new PartedText("é<", ["日本", "\"&"], new() { ["ключ"] = ["ü", "\\"] }));

    // A part begins as deep as its collection stands.
    [Theory]
    [InlineData(62)]
    [InlineData(63)]
    [InlineData(64)]
    [InlineData(65)]
    public async Task NestingIsCountedFromTheDocumentsStart(int depth)
    {
        var value = new PiecedStrictly(depth, [1, 2, 3]);
        for (int i = 1; i < depth; i++)
            value = new PiecedStrictly(i, null) { Names = null!, Inner = value };
        Exception? whole = Record.Exception(() => JsonTarget.ToText(value));
        if (whole is null)
        {
            Assert.Equal(JsonTarget.ToText(value), await WriteAsync(value, 1));
            return;
        }

        Exception? inParts = await Record.ExceptionAsync(() => WriteAsync(value, 1));
        Assert.Equal((whole.GetType(), whole.Message), (inParts?.GetType(), inParts?.Message));
    }

    // Equal to each other for everyone else, they don't fit into one part.
    [Fact]
    public Task ACollectionCanTellEqualElementsApart() => SameAtEachSize(new PartedByIdentity
    {
        Texts = new(ReferenceEqualityComparer.Instance as IEqualityComparer<object?>) { "b", "a", new string("a"), new string('a', 1) },
        ByKey = new(ReferenceEqualityComparer.Instance as IEqualityComparer<object?>) { ["k"] = 1, [new string("k")] = 2, [new string('k', 1)] = 3 },
    });

    [Fact]
    public Task ElementsOfDerivedTypesAreWhole() => SameAtEachSize(new PiecedList("x", [new PiecedA([1, 2]), new PiecedBase(), new PiecedB(null)]));

    [Fact]
    public async Task AListedTypeIsWrittenInPartsToo()
    {
        Dictionary<DayOfWeek, List<PiecedLine>> value = new() { [DayOfWeek.Monday] = [new() { Text = "a" }, new()], [DayOfWeek.Friday] = [] };
        string expected = value.ToJson();
        Assert.Equal("""{"Monday":[{"Text":"a","Places":null},{"Text":null,"Places":null}],"Friday":[]}""", expected);

        Dictionary<string, PiecedLine> many = Enumerable.Range(0, 2000).ToDictionary(static number => $"{number}", static _ => new PiecedLine { Text = new string('x', 1000) });
        await IsSentInParts(many.ToJson(), stream => many.WriteJsonAsync(stream));
    }

    // The other end gets at most a part, and what is larger than one only because of its last value.
    [Fact]
    public async Task ALargeDocumentIsSentInParts()
    {
        var value = new Pieced { Count = 3, Inner = new Pieced { Numbers = s_many }, Names = [.. Enumerable.Repeat("name", 100_000)] };
        await IsSentInParts(value.ToJson(), stream => value.WriteJsonAsync(stream));
    }

    [Fact]
    public async Task ASmallDocumentIsSentAtOnce()
    {
        var stream = new RecordingStream();
        await new Pieced { Numbers = s_many[..100_000] }.WriteJsonAsync(stream);

        Assert.Equal(1, stream.Writes);
    }

    // Written twice, it would have nothing the second time.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task WhatCanBeReadOnceIsReadOnce(bool isLate)
    {
        int reads = 0;
        var value = new PartedOnce { Title = "t", First = isLate ? null : Once(5), Middle = s_many, Last = Once(6) };
        var stream = new RecordingStream();
        await value.WriteJsonAsync(stream);

        Assert.Equal(isLate ? 1 : 2, reads);
        Assert.Equal(new PartedOnce { Title = "t", First = isLate ? null : [5], Middle = s_many, Last = [6] }.ToJson(), stream.Text);
        Assert.Equal(isLate, stream.Writes > 1);

        IEnumerable<int> Once(int number)
        {
            reads++;
            yield return number;
        }
    }

    [Fact]
    public async Task AConverterIsCalledOnce()
    {
        var text = new CountedText("x");
        await new PartedWithConverter(text, s_many).WriteJsonAsync(new RecordingStream());

        Assert.Equal(1, text.Reads);
    }

    // One that is written by hand has its own Dispose, which has to come at the end too.
    [Fact]
    public async Task EachEnumeratorIsClosedOnce()
    {
        var last = new ClosingNumbers();
        await new PartedOnce { Title = "t", Middle = s_many, Last = last }.WriteJsonAsync(new RecordingStream());
        Assert.Equal(1, last.Closed);
    }

    private sealed class ClosingNumbers : IEnumerable<int>, IEnumerator<int>
    {
        public int Closed { get; private set; }

        public int Current { get; private set; }

        object System.Collections.IEnumerator.Current => Current;

        public IEnumerator<int> GetEnumerator() => this;

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => this;

        public bool MoveNext() => ++Current < 5;

        public void Reset() => throw new NotSupportedException();

        public void Dispose() => Closed++;
    }

    [Fact]
    public async Task WhatIsOpenIsClosedAfterAnError()
    {
        int closed = 0;
        var value = new PartedOnce { Title = "t", Middle = s_many, Last = Numbers() };
        await Assert.ThrowsAsync<IOException>(async () => await value.WriteJsonAsync(new RecordingStream(failAtWrite: 50)));
        Assert.Equal(1, closed);

        IEnumerable<int> Numbers()
        {
            try
            {
                for (int i = 0; ; i++)
                    yield return i;
            }
            finally
            {
                closed++;
            }
        }
    }

    // Half of a surrogate pair, NaN and too many levels are found wherever they are. Parts before them may have been sent.
    [Fact]
    public async Task ErrorsAreTheSame()
    {
        await Assert.ThrowsAnyAsync<Exception>(async () => await new Parted { Numbers = s_many, Value = double.NaN }.WriteJsonAsync(new RecordingStream()));

        foreach (int depth in (int[])[63, 64, 65])
        {
            var value = new Pieced();
            for (int i = 1; i < depth; i++)
                value = new Pieced { Inner = value };
            Assert.Equal(Outcome(() => value.ToJson()), Outcome(() => WriteAsync(value, 10).GetAwaiter().GetResult()));
        }

        static string Outcome(Func<string> write)
        {
            try
            {
                return write();
            }
            catch (JsonException error)
            {
                return error.Message;
            }
        }
    }

    [Fact]
    public async Task CancellationStopsBetweenTwoParts()
    {
        using var source = new CancellationTokenSource();
        var stream = new RecordingStream(onWrite: number =>
        {
            if (number == 3)
                source.Cancel();
        });
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await new Pieced { Numbers = s_many }.WriteJsonAsync(stream, source.Token));

        Assert.Equal(3, stream.Writes);
    }

    private static async Task IsSentInParts(string expected, Func<Stream, ValueTask> write)
    {
        var stream = new RecordingStream();
        await write(stream);

        Assert.Equal(expected, stream.Text);
        Assert.InRange(stream.Writes, expected.Length / (256 * 1024), int.MaxValue);
        Assert.True(stream.LongestWrite < 2 * PartOutput.UsualPartSize, $"{stream.LongestWrite} bytes at once");
    }

    private static async Task SameAtEachSize<T>(T value)
        where T : IJson<T>
    {
        string expected = JsonTarget.ToText(value);
        for (int size = 1; size <= expected.Length + 1; size++)
        {
            string actual = await WriteAsync(value, size);
            Assert.True(expected == actual, $"parts of {size}\nexpected {expected}\nactual   {actual}");
        }
    }

    private static async Task<string> WriteAsync<T>(T value, int partSize)
        where T : IJson<T>
    {
        using var stream = new MemoryStream();
        using var text = new PooledOutput();
        var outline = new OutputOutline(text);
        var writer = new JsonWriter(text, outline);
        value.WriteJson(ref writer);
        writer.End(text);
        using (var output = new PartOutput(stream, text.WrittenMemory, outline.First, partSize))
            await output.SendAsync(CancellationToken.None);
        return Encoding.UTF8.GetString(stream.ToArray());
    }
}
