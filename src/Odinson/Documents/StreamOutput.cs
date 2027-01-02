namespace Odinson.Documents;

// Sends what is written each time there is enough of it, so that a large document is never in memory as a whole.
internal sealed class StreamOutput(Stream stream, int partSize = StreamOutput.UsualPartSize) : PooledOutput(Math.Min(partSize, InitialSize))
{
    public const int UsualPartSize = 16 * 1024;

    // What is left at the end.
    public void SendRest() => stream.Write(Written);

    protected override void MakeRoom(int size)
    {
        if (Length + (long)size > partSize)
        {
            stream.Write(Written);
            Reset();
            if (Free >= size)
                return;
        }

        // One buffer for all of the next part.
        Join(Math.Max(size, partSize - Length));
    }
}
