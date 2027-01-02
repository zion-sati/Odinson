using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;

namespace Odinson.Tests.Streams;

// Asynchronous methods that really wait. In the build for .NET 11 the runtime suspends them, before that the compiler's code does.
public sealed class SuspensionTests
{
    private static readonly byte[] s_wrong = """{"Count":1,"Numbers":[1,2,"x"]}"""u8.ToArray();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AnErrorNamesItsCallers(bool waits)
    {
        var error = await Assert.ThrowsAsync<JsonException>(() => ReadForTheTrace(new PieceStream(s_wrong, 3, waits)));
        Assert.Contains(nameof(ReadForTheTrace), error.StackTrace, StringComparison.Ordinal);
        Assert.Contains("ReadToEndAsync", error.StackTrace, StringComparison.Ordinal);

        error = await Assert.ThrowsAsync<JsonException>(() => ReadElementsForTheTrace(new PieceStream([(byte)'[', .. s_wrong, (byte)']'], 3, waits)));
        Assert.Contains(nameof(ReadElementsForTheTrace), error.StackTrace, StringComparison.Ordinal);

        var gone = await Assert.ThrowsAsync<IOException>(() => WriteForTheTrace(new RecordingStream(failAtWrite: 2)));
        Assert.Contains(nameof(WriteForTheTrace), gone.StackTrace, StringComparison.Ordinal);
        Assert.Contains("SendAsync", gone.StackTrace, StringComparison.Ordinal);
    }

    // The other end says nothing more. Only the token ends the wait.
    [Theory]
    [InlineData(10)]
    [InlineData(1_500_000)]
    public async Task AWaitThatNeverEndsCanBeCanceled(int after)
    {
        byte[] json = Encoding.UTF8.GetBytes($$"""{"Numbers":[{{string.Join(',', Enumerable.Repeat("12345", 400_000))}}]}""");
        using var source = new CancellationTokenSource();
        var stream = new SilentStream(json, after);
        Task<Pieced?> read = Pieced.FromJsonAsync(stream, source.Token).AsTask();
        await stream.Silent.WaitAsync(TimeSpan.FromSeconds(30));
        Assert.False(read.IsCompleted);

        source.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => read.WaitAsync(TimeSpan.FromSeconds(30)));
    }

    // Many at once, which go from thread to thread, each with its own input.
    [Fact]
    public async Task DocumentsDontMix()
    {
        await Task.WhenAll(Enumerable.Range(0, 200).Select(static async number =>
        {
            var value = new Pieced { Count = number, Numbers = [.. Enumerable.Repeat(number, 200 * number)] };
            var stream = new RecordingStream();
            await value.WriteJsonAsync(stream);
            Pieced? read = await Pieced.FromJsonAsync(new PieceStream(Encoding.UTF8.GetBytes(stream.Text), 1000 + number, waits: true));
            Assert.Equal(value.ToJson(), read?.ToJson());
        }));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static async Task ReadForTheTrace(Stream stream) => await Pieced.FromJsonAsync(stream);

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static async Task ReadElementsForTheTrace(Stream stream)
    {
        await foreach (Pieced? value in Pieced.FromJsonArrayAsync(stream))
            Assert.Null(value);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static async Task WriteForTheTrace(Stream stream) => await new Pieced { Numbers = [.. Enumerable.Range(0, 400_000)] }.WriteJsonAsync(stream);

    // Waits for ever after so many bytes.
    private sealed class SilentStream(byte[] json, int after) : MemoryStream(json)
    {
        private readonly TaskCompletionSource _silent = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task Silent => _silent.Task;

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            await Task.Yield();
            if (Position < after)
                return Read(buffer.Span[..(int)Math.Min(buffer.Length, after - Position)]);
            _silent.TrySetResult();
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return 0;
        }
    }
}
