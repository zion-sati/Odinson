using System.Buffers;
using System.Text;
using System.Text.Json;
using Odinson.Tests.Streams;

namespace Odinson.Tests.Reading;

[Json]
public partial record Note(string? Text);

// The scanner takes 32 or 16 bytes on x86, then 8, then one at a time. Whatever it looks for stands at every place of every length here.
public class StringEdgeTests
{
    private const int Longest = 80;

    // Escapes, characters that end a string, those next to them, and UTF-8 that is complete, cut off or wrong.
    public static TheoryData<string> Pieces => [.. new byte[][]
    {
        [.. "\\\""u8], [.. "\\n"u8], [.. "\\u00e9"u8], [.. "\""u8], [.. "\\"u8], [0x00], [0x1F], [0x20], [0x21], [0x23], [0x5B], [0x5D], [0x7F],
        [.. "é"u8], [.. "€"u8], [.. "😀"u8], [0x80], [0xA2], [0xC3], [0xDC], [0xE2, 0x82], [0xF0, 0x9F, 0x98], [0xC0, 0x80], [0xED, 0xA0, 0x80], [0xF4, 0x90, 0x80, 0x80], [0xFF],
    }.Select(Convert.ToHexString)];

    // Different characters, because one at the wrong place would not show among equal ones. Each length is read in one of four
    // ways: up to three one by one, as two fours or two eights that may overlap, or sixteen at a time.
    [Fact]
    public void AStringOfEveryLengthKeepsEachCharacterAtItsPlace()
    {
        for (int length = 0; length <= 70; length++)
        {
            string expected = string.Concat(Enumerable.Range('0', length).Select(static character => (char)character)).Replace('\\', '!');
            var reader = new JsonReader(Encoding.UTF8.GetBytes($"\"{expected}\""));
            Assert.Equal(expected, reader.GetString());
        }
    }

    [Theory]
    [MemberData(nameof(Pieces))]
    public void APieceIsReadAsTheReferenceReadsItAtEveryPlace(string hexadecimal)
    {
        byte[] piece = Convert.FromHexString(hexadecimal);
        for (int length = 0; length <= Longest; length++)
        {
            for (int place = 0; place <= length; place++)
            {
                byte[] json = [(byte)'"', .. Filled(place), .. piece, .. Filled(length - place), (byte)'"'];
                Reference.AssertSame(json, static (ref JsonReader reader) => reader.ReadString());
            }
        }
    }

    // What lies behind the document in memory would end the string.
    [Theory]
    [InlineData('a')]
    [InlineData('é')]
    [InlineData('\\')]
    public void AStringThatIsCutOffIsAnErrorWhateverFollowsInMemory(char last)
    {
        for (int length = 1; length <= Longest; length++)
        {
            byte[] memory = [(byte)'"', .. Filled(length - 1), .. Encoding.UTF8.GetBytes([last]), .. Encoding.UTF8.GetBytes(new string('"', 40))];
            ReadOnlySpan<byte> json = memory.AsSpan(0, memory.Length - 40);
            (_, JsonException? error) = Reference.Run(json, static (ref JsonReader reader) => reader.ReadString());
            Assert.Equal(json.Length - (last == '\\' ? 1 : 0), error?.BytePositionInLine);
        }
    }

    [Fact]
    public async Task ADocumentIsReadWhereverItIsSplit()
    {
        const string Text = "0123456789abcdefé\"\\\n€ghijklmnop😀qrstuvwxyz\u0001<ABCDEFGHIJKLMNOPQRSTUVWXYZ> the end";
        var note = new Note(Text);
        byte[] json = Encoding.UTF8.GetBytes("{\"Text\":\"0123456789abcdefé\\\"\\\\\\n€ghijklmnop😀qrstuvwxyz\\u0001<ABCDEFGHIJKLMNOPQRSTUVWXYZ> the end\"}");
        byte[] array = [(byte)'[', .. json, (byte)',', .. json, (byte)']'];
        byte[] lines = [.. json, (byte)'\n', .. json];

        for (int split = 1; split < json.Length; split++)
        {
            var second = new Segment(json.AsMemory(split));
            var first = new Segment(json.AsMemory(0, split), second);
            Assert.Equal(note, Note.FromJson(new ReadOnlySequence<byte>(first, 0, second, second.Memory.Length)));
            Assert.Equal(note, Note.FromJson(new PieceStream(json, split)));
        }

        // The first piece ends at each place once.
        for (int size = 1; size < array.Length; size++)
        {
            Assert.Equal((Note?[])[note, note], await Note.FromJsonArrayAsync(new PieceStream(array, size)).ToArrayAsync());
            Assert.Equal((Note?[])[note, note], await Note.FromJsonLinesAsync(new PieceStream(lines, size)).ToArrayAsync());
        }
    }

    private static byte[] Filled(int length) => [.. Enumerable.Repeat((byte)'a', length)];

    private sealed class Segment : ReadOnlySequenceSegment<byte>
    {
        public Segment(ReadOnlyMemory<byte> memory) => Memory = memory;

        public Segment(ReadOnlyMemory<byte> memory, Segment next)
        {
            Memory = memory;
            next.RunningIndex = memory.Length;
            Next = next;
        }
    }
}
