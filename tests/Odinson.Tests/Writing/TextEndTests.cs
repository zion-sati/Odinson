using System.Runtime.InteropServices;
using System.Text.Encodings.Web;
using System.Text.Json;
using Odinson.Tests.Reading;

namespace Odinson.Tests.Writing;

// The writer looks at many characters at once. None of them may be behind the text, and nothing may be written behind the
// buffer: here neither is possible.
public sealed class TextEndTests
{
    private static readonly JsonSerializerOptions s_relaxed = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    [Theory]
    [InlineData("a")]
    [InlineData("\u6F22")]
    [InlineData("a\u6F22")]
    [InlineData("\u00E9\n")]
    public void NothingBehindATextOrABufferIsTouched(string piece)
    {
        // Windows has no mmap, and the code is the same there.
        if (OperatingSystem.IsWindows())
            return;
        using var texts = new EndedMemory();
        using var buffers = new EndedMemory();
        for (int length = 0; length <= 100; length++)
        {
            string text = string.Concat(Enumerable.Repeat(piece, length))[..length];
            Span<char> atEnd = MemoryMarshal.Cast<byte, char>(texts.Last(length * sizeof(char)));
            text.CopyTo(atEnd);

            byte[] expected = JsonSerializer.SerializeToUtf8Bytes(text);
            var writer = new JsonWriter(buffers.Last(expected.Length));
            writer.PutString(atEnd);
            Assert.True(writer.TryEnd(out int written));
            Assert.Equal(expected, buffers.Last(expected.Length)[..written]);

            expected = JsonSerializer.SerializeToUtf8Bytes(text, s_relaxed);
            writer = new JsonWriter(buffers.Last(expected.Length));
            writer.PutRelaxedString(atEnd);
            Assert.True(writer.TryEnd(out written));
            Assert.Equal(expected, buffers.Last(expected.Length)[..written]);
        }
    }
}
