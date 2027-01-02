using System.Buffers;
using System.Text;
using System.Text.Json;

namespace Odinson.Tests.Writing;

public class JsonWriterTests
{
    private delegate void Write(ref JsonWriter writer);

    [Fact]
    public void EveryCharacterIsWrittenAsTheReferenceWritesIt()
    {
        for (int character = 0; character <= char.MaxValue; character++)
        {
            // Up to three characters one by one, up to seven as two halves, up to fifteen as two halves, and more in a loop.
            foreach (int length in (int[])[1, 3, 7, 8])
                AssertText($"{new string('a', length)}{(char)character}{new string('b', length)}");
        }
    }

    // Characters are copied four, eight, sixteen or thirty-two at a time, and the last ones may overlap those before. Among these are the
    // ones next to an unsafe one, and some whose lower byte is a safe character.
    [Fact]
    public void ACharacterIsWrittenAsTheReferenceWritesItAtEveryPlace()
    {
        string[] pieces = [.. "\0\n\u001f !\"#%&'(*+,;<=>?[\\]_`a~\u007f\u0080é\u0141\u0161\u2026\u2122\uff22\uffff\ud83d\ude00".Select(static c => c.ToString()), "\ud83d\ude00", "\"\""];
        foreach (string piece in pieces)
        {
            for (int length = 0; length <= 70; length++)
            {
                for (int place = 0; place <= length; place++)
                {
                    string text = $"{new string('a', place)}{piece}{new string('b', length - place)}";
                    byte[] expected = JsonSerializer.SerializeToUtf8Bytes(text);
                    Assert.Equal(expected, Into(expected.Length, text));
                    Assert.Null(Into(expected.Length - 1, text));
                }
            }
        }
    }

    // Characters outside ASCII are written sixteen or eight at a time. Anything else among them ends that, wherever it stands.
    [Fact]
    public void ACharacterInTextOutsideAsciiIsWrittenAsTheReferenceWritesItAtEveryPlace()
    {
        string[] pieces = ["", "a", "<", "\n", "\u007f", "\u0080", "\ud7ff", "\ud800", "\udfff", "\ue000", "\uffff", "\ud83d\ude00"];
        foreach (string piece in pieces)
        {
            for (int length = 0; length <= 42; length++)
            {
                for (int place = 0; place <= length; place++)
                {
                    string text = string.Concat(Enumerable.Range(0, place).Select(static i => (char)(0x65E5 + i * 0x0F1F % 0x6000))) +
                        piece + new string('\u09AF', length - place);
                    byte[] expected = JsonSerializer.SerializeToUtf8Bytes(text);
                    Assert.Equal(expected, Into(expected.Length, text));
                    Assert.Equal(expected, Into(expected.Length + 9, text));
                    Assert.Null(Into(expected.Length - 1, text));
                }
            }
        }
    }

    // Null if the buffer is too small.
    private static byte[]? Into(int size, string text)
    {
        byte[] buffer = new byte[size];
        var writer = new JsonWriter(buffer);
        writer.WriteString(text);
        return writer.TryEnd(out int length) ? buffer[..length] : null;
    }

    // Not a theory: an attribute can't hold half of a surrogate pair.
    [Fact]
    public void ATextIsWrittenAsTheReferenceWritesIt()
    {
        string[] texts = ["", "plain", "\ud83d\ude00", "\ud83d\ud83d\ude00\ude00", "x\ud83d", "\ude00\ud83d", "\"\\/\b\f\n\r\t\0"];
        foreach (string text in texts)
        {
            AssertText(text);
            AssertText(new string('a', 250) + text + new string('é', 300) + text + new string('b', 1000));
        }
    }

    [Fact]
    public void ANumberIsWrittenAsTheReferenceWritesIt()
    {
        foreach (long value in (long[])[0, -1, 9, 10, 12345, int.MinValue, long.MinValue, long.MaxValue])
            AssertWritten(JsonSerializer.SerializeToUtf8Bytes(value), (ref JsonWriter writer) => writer.WriteNumber(value));
        foreach (ulong value in (ulong[])[0, 7, uint.MaxValue, ulong.MaxValue])
            AssertWritten(JsonSerializer.SerializeToUtf8Bytes(value), (ref JsonWriter writer) => writer.WriteNumber(value));
        foreach (decimal value in (decimal[])[0, 1.50m, -0.0m, 0.00m, 79228162514264337593543950335m, -0.0000000000000000000000000001m])
            AssertWritten(JsonSerializer.SerializeToUtf8Bytes(value), (ref JsonWriter writer) => writer.WriteNumber(value));

        var random = new Random(1);
        for (int i = 0; i < 20_000; i++)
        {
            int bits = random.Next(1, 40);
            var value = new decimal((int)random.NextInt64(1L << Math.Min(bits, 32)), bits > 32 ? random.Next(3) : 0, bits == 39 ? 1 : 0, random.Next(2) == 0, (byte)random.Next(29));
            AssertWritten(JsonSerializer.SerializeToUtf8Bytes(value), (ref JsonWriter writer) => writer.WriteNumber(value));
        }

        // Every number of digits and of places, and a buffer with room for just that.
        foreach (uint digits in (uint[])[1, 10, 12, 123, 1234, 12345, 123456, 1234567, 12345678, 123456789, uint.MaxValue])
        {
            for (byte scale = 0; scale <= 28; scale++)
            {
                foreach (bool isNegative in (bool[])[false, true])
                {
                    var value = new decimal((int)digits, 0, 0, isNegative, scale);
                    AssertWritten(JsonSerializer.SerializeToUtf8Bytes(value), (ref JsonWriter writer) => writer.WriteNumber(value));
                }
            }
        }

        double[] doubles = [0, -0.0, 1, 0.1, 1e21, 1e-7, 1e15, 1e16, double.MaxValue, double.Epsilon, double.MinValue, 123456789.125];
        foreach (double value in doubles.Concat(Enumerable.Range(0, 5000).Select(_ => BitConverter.Int64BitsToDouble(random.NextInt64()))).Where(double.IsFinite))
            AssertWritten(JsonSerializer.SerializeToUtf8Bytes(value), (ref JsonWriter writer) => writer.WriteNumber(value));
        foreach (float value in doubles.Select(static value => (float)value).Concat(Enumerable.Range(0, 5000).Select(_ => BitConverter.Int32BitsToSingle(random.Next()))).Where(float.IsFinite))
            AssertWritten(JsonSerializer.SerializeToUtf8Bytes(value), (ref JsonWriter writer) => writer.WriteNumber(value));
    }

    [Fact]
    public void CommasStandBetweenValues() =>
        AssertWritten("""{"a":1,"b":[true,null,"x",{},[],{"c":false},-2],"d":{},"e":1.5}"""u8, static (ref JsonWriter writer) =>
        {
            writer.WriteStartObject();
            writer.WritePropertyName("a");
            writer.WriteNumber(1);
            writer.WritePropertyName("b");
            writer.WriteStartArray();
            writer.WriteBoolean(true);
            writer.WriteNull();
            writer.WriteString("x");
            writer.WriteStartObject();
            writer.WriteEndObject();
            writer.WriteStartArray();
            writer.WriteEndArray();
            writer.WriteStartObject();
            writer.WritePropertyName("c");
            writer.WriteBoolean(false);
            writer.WriteEndObject();
            writer.WriteNumber(-2);
            writer.WriteEndArray();
            writer.WritePropertyName("d");
            writer.WriteStartObject();
            writer.WriteEndObject();
            writer.WritePropertyName("e");
            writer.WriteNumber(1.5m);
            writer.WriteEndObject();
        });

    // Generated code puts its own commas, and a converter that it calls starts without one.
    [Fact]
    public void AConverterWritesBetweenGeneratedParts() =>
        AssertWritten("""{"a":1,"b":[2,{},3]}"""u8, static (ref JsonWriter writer) =>
        {
            writer.PutStart((byte)'{');
            writer.PutRaw("\"a\":"u8);
            writer.WriteNumber(1);
            writer.PutRaw(",\"b\":"u8);
            writer.WriteStartArray();
            writer.WriteNumber(2);
            writer.PutStart((byte)'{');
            writer.PutEnd((byte)'}');
            writer.WriteNumber(3);
            writer.WriteEndArray();
            writer.PutEnd((byte)'}');
        });

    [Fact]
    public void TheFirstErrorCounts()
    {
        var writer = new JsonWriter(new byte[2]);
        writer.WriteString("abc");
        writer.WriteNumber(double.NaN);
        Assert.False(writer.TryEnd(out _));
    }

    [Fact]
    public void NestingIsLimited()
    {
        var output = new ArrayBufferWriter<byte>();
        var writer = new JsonWriter(output);
        for (int i = 0; i < 64; i++)
            writer.WriteStartArray();
        for (int i = 0; i < 64; i++)
            writer.WriteEndArray();
        Assert.Null(EndError(ref writer));
        Assert.Equal(128, output.WrittenCount);

        // One more, with room and after the buffer was full.
        foreach (int length in (int[])[100, 10])
        {
            Assert.Throws<JsonException>(() =>
            {
                var small = new JsonWriter(new byte[length]);
                for (int i = 0; i < 65; i++)
                    small.WriteStartObject();
            });
        }
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void ANumberThatJsonLacksIsAnError(double value)
    {
        var writer = new JsonWriter(new ArrayBufferWriter<byte>());
        writer.WriteNumber(value);
        Assert.IsType<ArgumentException>(EndError(ref writer));

        writer = new JsonWriter(new ArrayBufferWriter<byte>());
        writer.WriteNumber((float)value);
        Assert.IsType<ArgumentException>(EndError(ref writer));

        // It is not that the buffer is too small.
        writer = new JsonWriter(new byte[100]);
        writer.WriteNumber(value);
        Exception? error = null;
        try
        {
            writer.TryEnd(out _);
        }
        catch (ArgumentException caught)
        {
            error = caught;
        }

        Assert.NotNull(error);
    }

    private static void AssertText(string text) =>
        AssertWritten(JsonSerializer.SerializeToUtf8Bytes(text), (ref JsonWriter writer) => writer.WriteString(text));

    // Through an output, and into buffers that are too small, just large enough, and larger.
    private static void AssertWritten(ReadOnlySpan<byte> expected, Write write)
    {
        var output = new ExactOutput();
        var writer = new JsonWriter(output);
        write(ref writer);
        writer.End();
        Assert.Equal(Encoding.UTF8.GetString(expected), Encoding.UTF8.GetString(output.Written));

        byte[] buffer = new byte[expected.Length + 40];
        int smallest = expected.Length > 80 ? expected.Length - 3 : 0;
        for (int size = smallest; size <= buffer.Length; size++)
        {
            Array.Fill(buffer, (byte)'#');
            writer = new JsonWriter(buffer.AsSpan(0, size));
            write(ref writer);
            bool fits = writer.TryEnd(out int written);

            Assert.True(fits == size >= expected.Length, $"{Encoding.UTF8.GetString(expected)} in {size}");
            Assert.False(buffer.AsSpan(size).ContainsAnyExcept((byte)'#'));
            if (fits)
                Assert.True(expected.SequenceEqual(buffer.AsSpan(0, written)));
        }
    }

    private static Exception? EndError(ref JsonWriter writer)
    {
        try
        {
            writer.End();
            return null;
        }
        catch (Exception error)
        {
            return error;
        }
    }
}
