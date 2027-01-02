using Odinson.Documents;

namespace Odinson.Tests.Documents;

// The output is a row of buffers, which become one array or one buffer at the end.
public sealed class PooledOutputTests
{
    [Theory]
    [InlineData(1, 5000)]
    [InlineData(700, 3000)]
    [InlineData(4096, 400)]
    [InlineData(200_000, 12)]
    public void WhatIsWrittenComesOutInItsOrder(int largest, int count)
    {
        var random = new Random(largest);
        var expected = new MemoryStream();
        using var taken = new PooledOutput();
        using var joined = new PooledOutput();
        for (int i = 0; i < count; i++)
        {
            byte[] piece = new byte[random.Next(largest + 1)];
            random.NextBytes(piece);
            expected.Write(piece);
            foreach (PooledOutput output in new[] { taken, joined })
            {
                // Some of what is asked for stays unused, as by a value that needed less.
                Span<byte> room = output.GetSpan(piece.Length + random.Next(20));
                piece.CopyTo(room);
                output.Advance(piece.Length);
            }

            Assert.Equal(expected.Length, taken.Length);
            if (i % 50 == 0)
                Assert.True(expected.ToArray().AsSpan().SequenceEqual(joined.Written));
        }

        Assert.True(expected.ToArray().AsSpan().SequenceEqual(joined.WrittenMemory.Span));
        Assert.True(expected.ToArray().AsSpan().SequenceEqual(taken.TakeBytes()));
    }

    // What a long string is written into is the whole document's buffer then, and not copied at the end.
    [Theory]
    [InlineData(1, 100_000)]
    [InlineData(900, 1_000_000)]
    [InlineData(1, 1 << 20)]
    public void TheLittleBeforeALongStringMoves(int before, int length)
    {
        using var output = new PooledOutput();
        output.GetSpan(before)[..before].Fill((byte)'a');
        output.Advance(before);
        Memory<byte> room = output.GetMemory(length);
        room.Span[..length].Fill((byte)'b');
        output.Advance(length);

        Assert.True(room[..length].Span.Overlaps(output.Written[before..], out int distance) && distance == 0);
        Assert.Equal(before, output.Written.IndexOf((byte)'b'));
        Assert.Equal(before + length, output.Length);
    }

    [Fact]
    public void AnOutputStartsAgainAfterManyParts()
    {
        using var output = new PooledOutput();
        for (int i = 0; i < 300; i++)
        {
            output.GetSpan(1000).Fill(1);
            output.Advance(1000);
        }

        output.Reset();
        output.GetSpan(1)[0] = 7;
        output.Advance(1);

        Assert.Equal(1, output.Length);
        Assert.Equal([7], output.TakeBytes());
    }
}
