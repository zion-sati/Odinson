using System.Text;

namespace Odinson.Tests.Streams;

// Documents of more than a megabyte whose elements are long, in parts and pieces of their usual size. One element can fill what
// is left of a buffer, a whole one or several.
public sealed class LongElementTests
{
    private const int Kilobyte = 1024;

    public static TheoryData<int> Lengths => [1000, 5000, 20_000, 30_000, 100_000, 500_000, 2_000_000, 4_000_000];

    // The sizes at which the library changes what it does.
    public static TheoryData<int> Limits => [8 * Kilobyte, 16 * Kilobyte, 64 * Kilobyte, 128 * Kilobyte, 240 * Kilobyte, 256 * Kilobyte, 512 * Kilobyte, 1024 * Kilobyte];

    [Theory]
    [MemberData(nameof(Lengths))]
    public async Task EachKindOfCollectionIsWrittenRight(int length)
    {
        int count = Math.Max(5, 1_300_000 / length);
        string[] texts = [.. Enumerable.Range(0, count).Select(number => Text(number, length + number))];
        await Same(new PiecedLongValues { Texts = [.. texts] });
        await Same(new PiecedLongValues { Bytes = [.. texts.Select(Encoding.UTF8.GetBytes)] });
        await Same(new PiecedLongValues { Set = [.. texts] });
        await Same(new PiecedLongValues { ByName = texts.ToDictionary(static text => text, static text => text[..10]) });
        await Same(new PiecedLongValues { ByName = texts.ToDictionary(static text => text[..10], static text => text) });
        await Same(new PiecedLongValues { Inner = [.. texts.Select(static text => new PiecedLongValues { Texts = ["a", text, "b"], Bytes = [[1, 2], Encoding.UTF8.GetBytes(text)] })] });
        await Same(new PiecedLongValues { Lists = texts.Select(static (text, number) => (text, number)).ToDictionary(static pair => pair.number, static pair => new List<string> { pair.text, "", pair.text }) });
    }

    // One element's end moves over each place around the limit.
    [Theory]
    [MemberData(nameof(Limits))]
    public async Task AnElementCanEndAtEachPlace(int limit)
    {
        string rest = Text(1, 1_100_000);
        for (int length = limit - 40; length <= limit + 8; length += 3)
            await Same(new PiecedLongValues { Texts = ["first", Text(2, length), "second", Text(3, length), "third", rest, "last"] });
    }

    [Fact]
    public async Task ShortAndLongElementsMix()
    {
        int[] lengths = [0, 1, 3, 200, 70_000, 5, 30_000, 250_000, 9, 1_100_000, 2, 2, 300_000];
        await Same(new PiecedLongValues
        {
            Texts = [.. Enumerable.Range(0, 60).Select(number => Text(number, lengths[number % lengths.Length]))],
            ByName = Enumerable.Range(0, 60).ToDictionary(static number => $"name {number}", number => Text(number, lengths[number * 5 % lengths.Length])),
        });
    }

    private static async Task Same(PiecedLongValues value)
    {
        byte[] expected = value.ToJsonUtf8Bytes();
        Assert.InRange(expected.Length, (1024 * Kilobyte) + 1, int.MaxValue);
        using var output = new MemoryStream();
        await value.WriteJsonAsync(output);
        Assert.True(expected.AsSpan().SequenceEqual(output.GetBuffer().AsSpan(0, (int)output.Length)), $"Not the same from byte {expected.AsSpan().CommonPrefixLength(output.GetBuffer())}");

        using var input = new PieceStream(expected, 100_000, waits: true);
        PiecedLongValues? read = await PiecedLongValues.FromJsonAsync(input);
        Assert.True(expected.AsSpan().SequenceEqual(read?.ToJsonUtf8Bytes()));
    }

    // No two are the same, and some characters are escaped or longer than a byte.
    private static string Text(int number, int length)
    {
        char[] text = new char[length];
        for (int i = 0; i < length; i++)
            text[i] = i % 97 == 50 ? '\n' : i % 101 == 60 ? 'é' : (char)('a' + ((i + number) % 26));
        $"{number:D9}".AsSpan(0, Math.Min(9, length)).CopyTo(text);
        return new string(text);
    }
}
