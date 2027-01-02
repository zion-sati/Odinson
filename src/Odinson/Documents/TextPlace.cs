namespace Odinson.Documents;

// Counts lines and columns of a document that is read bit by bit.
internal static class TextPlace
{
    private const byte LineFeed = (byte)'\n';

    public static void Pass(ReadOnlySpan<byte> used, ref long line, ref long column)
    {
        int last = used.LastIndexOf(LineFeed);
        if (last >= 0)
        {
            line += used.Count(LineFeed);
            column = used.Length - last - 1;
        }
        else
        {
            column += used.Length;
        }
    }
}
