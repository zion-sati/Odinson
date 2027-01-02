using System.Buffers;
using System.Text;
using System.Text.Json.Serialization;
using Odinson.Documents;
using Odinson.Reading;

namespace Odinson.Tests.Documents;

[Json]
public partial class Login
{
    public string? Password { get; set; }
    public string? Broken { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenReading)]
    public double Number { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenReading)]
    public string? Last => Fails ? throw new InvalidOperationException() : null;

    internal bool Fails { get; set; }
}

// What a document held must not be found by the next one who rents a buffer.
[Collection(nameof(SharedBufferTests))]
[CollectionDefinition(nameof(SharedBufferTests), DisableParallelization = true)]
public sealed class SharedBufferTests
{
    private const string Secret = "correct horse battery staple";

    [Theory]
    [InlineData(1)]
    [InlineData(200)]
    [InlineData(5000)]
    [InlineData(20_000)]
    public void NothingIsLeftBehind(int repeats)
    {
        string password = Repeat(repeats);
        string json = "{\"Password\":\"" + password + "\\n\"}";
        byte[] bytes = Encoding.UTF8.GetBytes(json);
        var login = new Login { Password = password };

        AssertClean(() => Login.FromJson(json));
        AssertClean(() => Login.FromJson(bytes));
        AssertClean(() => Login.FromJson(Split(bytes)));
        AssertClean(() => Login.FromJson(new MemoryStream(bytes)));
        AssertClean(() => login.ToJson());
        AssertClean(() => login.ToJsonUtf8Bytes());
        AssertClean(() => login.WriteJson(Stream.Null));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(200)]
    [InlineData(5000)]
    [InlineData(20_000)]
    public void NothingIsLeftBehindByAnError(int repeats)
    {
        string password = Repeat(repeats);
        string cutOff = "{\"Password\":\"" + password + "\\n\",\"Broken\":";
        byte[] bytes = Encoding.UTF8.GetBytes(cutOff);
        byte[] halfPair = Encoding.UTF8.GetBytes("{\"Password\":\"" + password + "\\uD800\"}");

        AssertClean(() => Login.FromJson(cutOff));
        AssertClean(() => Login.FromJson(cutOff + '\uD800'));
        AssertClean(() => Login.FromJson(halfPair));
        AssertClean(() => Login.FromJson(Split(bytes)));
        AssertClean(() => Login.FromJson(new MemoryStream(bytes)));
        AssertClean(() => new Login { Password = password, Number = double.NaN }.ToJson());
        AssertClean(() => new Login { Password = password, Fails = true }.ToJson());
        AssertClean(() => new Login { Password = password, Fails = true }.WriteJson(Stream.Null));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(200)]
    [InlineData(5000)]
    [InlineData(20_000)]
    public void NothingIsLeftBehindByAsyncMethods(int repeats)
    {
        string password = Repeat(repeats);
        byte[] one = Encoding.UTF8.GetBytes("{\"Password\":\"" + password + "\\n\"}");
        byte[] array = Encoding.UTF8.GetBytes("[{\"Password\":\"" + password + "\"}, {\"Password\":\"" + password + "\"},{}]");
        byte[] cutOff = one[..^1];
        var login = new Login { Password = password };
        var failing = new Login { Password = password, Fails = true };

        AssertClean(() => Wait(Login.FromJsonAsync(new MemoryStream(one)).AsTask()));
        AssertClean(() => Wait(Login.FromJsonAsync(new MemoryStream(cutOff)).AsTask()));
        AssertClean(() => Wait(Login.FromJsonAsync(new BrokenStream(one)).AsTask()));
        AssertClean(() => Wait(ReadAsync(Login.FromJsonArrayAsync(new MemoryStream(array)), int.MaxValue)));
        AssertClean(() => Wait(ReadAsync(Login.FromJsonArrayAsync(new MemoryStream(array)), 1)));
        AssertClean(() => Wait(ReadAsync(Login.FromJsonArrayAsync(new MemoryStream(array[..^3])), int.MaxValue)));
        AssertClean(() => Wait(ReadAsync(Login.FromJsonLinesAsync(new BrokenStream(one)), int.MaxValue)));
        AssertClean(() => Wait(login.WriteJsonAsync(Stream.Null).AsTask()));
        AssertClean(() => Wait(failing.WriteJsonAsync(Stream.Null).AsTask()));
        AssertClean(() => Wait(Login.WriteJsonArrayAsync(Stream.Null, Values(login, login, new Login())).AsTask()));
        AssertClean(() => Wait(Login.WriteJsonLinesAsync(Stream.Null, Values(login, failing)).AsTask()));
    }

    // The first value moves out of the way of the second, and what is read last is short.
    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(4096)]
    [InlineData(1 << 20)]
    public void NothingIsLeftBehindWhereAValueWasMoved(int pieces)
    {
        string text = "[" + new string(' ', 16_200) + "{\"Password\":\"" + Repeat(30) + "\"}" + new string(' ', 15_000) + ",{}]";
        AssertClean(() => Wait(ReadAsync(Login.FromJsonArrayAsync(new Streams.PieceStream(Encoding.UTF8.GetBytes(text), pieces)), int.MaxValue)));
    }

    [Fact]
    public void AnOutputIsClearedWithoutKnowingWhatWasWritten()
    {
        var output = new PooledOutput();
        Encoding.UTF8.GetBytes(Secret, output.GetMemory().Span);

        AssertClean(output.Dispose);
        output.Dispose();
    }

    // Clearing it before each of the small values that follow would take longer than writing them.
    [Fact]
    public void AnOutputDoesNotKeepTheBufferOfALargeValue()
    {
        using var output = new PooledOutput();
        output.GetSpan(1 << 20);
        output.Advance(1 << 20);

        output.Reset();

        Assert.InRange(output.GetMemory().Length, 1, 64 * 1024);
        Assert.True(output.Written.IsEmpty);
    }

    [Theory]
    [InlineData(100)]
    [InlineData(1 << 20)]
    public void AnOutputThatStartsAgainIsCleared(int size)
    {
        var output = new PooledOutput();
        AssertClean(() =>
        {
            Encoding.UTF8.GetBytes(Secret, output.GetSpan(size));
            output.Reset();
            output.Dispose();
        });
    }

    // Without the runtime's string builders, which use the pool themselves and leave the text there.
    private static string Repeat(int count) => new StringBuilder(Secret.Length * count).Insert(0, Secret, count).ToString();

    // The decoder stores sixteen characters at a time, and so some after the last one that counts.
    [Theory]
    [InlineData("")]
    [InlineData("\\n")]
    [InlineData("\\uD800")]
    [InlineData("\u00FF")]
    public void NothingIsLeftBehindTheEndOfDecodedText(string end)
    {
        for (int count = 90; count < 130; count++)
        {
            string text = string.Concat(Enumerable.Repeat("\u65E5\u672C~~~~~~\u00E9", count / 3)) + new string('~', count % 17);

            // A single byte of 255 is not UTF-8.
            byte[] raw = [.. Encoding.UTF8.GetBytes(text), .. Encoding.Latin1.GetBytes(end), .. Encoding.UTF8.GetBytes(new string('\u672C', 9))];
            ForEachSize(static _ => { }, Clear<char>);

            TextDecoder.TryGetString(raw, TextTraits.Escaped | TextTraits.NonAscii, out _);

            ForEachSize(static _ => { }, AssertEmpty);
        }
    }

    // The test host uses the pool too, so a buffer may hold other text.
    private static void AssertEmpty(int size)
    {
        char[][] rented = Rent<char>(size);
        foreach (char[] buffer in rented)
            Assert.Equal(-1, buffer.AsSpan().IndexOfAny("\u65E5\u672C~\u00E9\uD800\u00FF"));
        Return(rented);
    }

    private static void AssertClean(Action run)
    {
        ForEachSize(Clear<byte>, Clear<char>);
        try
        {
            run();
        }
        catch (Exception error) when (error is System.Text.Json.JsonException or ArgumentException or InvalidOperationException)
        {
        }

        ForEachSize(static size => AssertNoneHolds("horse battery"u8, size), static size => AssertNoneHolds("horse battery".AsSpan(), size));
    }

    private static void ForEachSize(Action<int> bytes, Action<int> characters)
    {
        for (int size = 16; size <= 1 << 20; size *= 2)
        {
            bytes(size);
            characters(size);
        }
    }

    // A pool without a buffer makes a new one and doesn't clear it. Then it can hold a string that is no longer in use.
    private static void Clear<T>(int size)
    {
        T[][] rented = Rent<T>(size);
        foreach (T[] buffer in rented)
            Array.Clear(buffer);
        Return(rented);
    }

    // Nothing here may use the pool otherwise, as LINQ does.
    private static void AssertNoneHolds<T>(ReadOnlySpan<T> secret, int size)
        where T : IEquatable<T>
    {
        T[][] rented = Rent<T>(size);
        foreach (T[] buffer in rented)
            Assert.True(buffer.AsSpan().IndexOf(secret) < 0, $"A buffer of {buffer.Length} {typeof(T).Name}s holds the secret.");
        Return(rented);
    }

    // More than one thread keeps for itself.
    private static T[][] Rent<T>(int size)
    {
        var rented = new T[4][];
        for (int i = 0; i < rented.Length; i++)
            rented[i] = ArrayPool<T>.Shared.Rent(size);
        return rented;
    }

    private static void Return<T>(T[][] rented)
    {
        foreach (T[] buffer in rented)
            ArrayPool<T>.Shared.Return(buffer);
    }

    // On this thread, whose part of the pool the check then looks at.
    private static void Wait(Task task)
    {
        Assert.True(task.IsCompleted);
        task.GetAwaiter().GetResult();
    }

    private static async Task ReadAsync(IAsyncEnumerable<Login?> values, int count)
    {
        await foreach (Login? _ in values)
        {
            if (--count == 0)
                break;
        }
    }

    private static async IAsyncEnumerable<Login?> Values(params Login?[] values)
    {
        foreach (Login? value in values)
            yield return value;
        await Task.CompletedTask;
    }

    private static ReadOnlySequence<byte> Split(byte[] bytes)
    {
        var second = new Segment(bytes.AsMemory(bytes.Length / 2), null);
        var first = new Segment(bytes.AsMemory(0, bytes.Length / 2), second);
        return new ReadOnlySequence<byte>(first, 0, second, second.Memory.Length);
    }

    // Fills the buffer it is given and then fails, without saying how much it filled.
    private sealed class BrokenStream(byte[] bytes) : MemoryStream
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            bytes.AsSpan(0, Math.Min(bytes.Length, buffer.Length)).CopyTo(buffer.Span);
            throw new InvalidOperationException("The other end is gone.");
        }
    }

    private sealed class Segment : ReadOnlySequenceSegment<byte>
    {
        public Segment(ReadOnlyMemory<byte> memory, Segment? next)
        {
            Memory = memory;
            if (next is null)
                return;
            next.RunningIndex = memory.Length;
            Next = next;
        }
    }
}
