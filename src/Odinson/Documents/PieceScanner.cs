using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Odinson.Reading;

namespace Odinson.Documents;

// Looks for the places where an open object or array can be cut, while its bytes arrive: the commas between its own members or
// elements, and its end. It looks at each byte once. It does not check the JSON: whatever is wrong with it, the reader finds
// afterwards. All places count from where the scan began.
internal struct PieceScanner
{
    public const int NotFound = -1;

    private int _scanned;
    private int _depth;
    private ulong _isNextEscaped;
    private ulong _inString;

    public PieceScanner()
    {
    }

    public int LastComma { get; private set; } = NotFound;

    // The comma before the last one.
    public int CommaBefore { get; private set; } = NotFound;

    // How many commas there are up to the last one.
    public int Commas { get; private set; }

    // The bracket that closes the object or array.
    public int End { get; private set; } = NotFound;

    // The bytes are all there are since the beginning, those of the last call included. The result knows all of them. This one
    // stops before the last bytes that are no whole block, which are looked at once more when the others are there.
    public PieceScanner Scan(ReadOnlySpan<byte> bytes)
    {
        ref byte first = ref MemoryMarshal.GetReference(bytes);
        while (End == NotFound && bytes.Length - _scanned >= ByteBlock.Length)
        {
            bool isText = Scan(ByteBlock.Read(ref Unsafe.Add(ref first, _scanned)));
            _scanned += ByteBlock.Length;
            if (isText)
                _scanned += CountText(bytes[_scanned..]);
        }

        PieceScanner ahead = this;
        if (End == NotFound && _scanned < bytes.Length)
            ahead.Scan(ByteBlock.ReadLast(bytes[_scanned..]));
        return ahead;
    }

    // The bytes up to one of the two commas that were seen are used. The result is how many members or elements they were.
    public int Cut(in PieceScanner seen, int comma)
    {
        int count = comma + 1;
        int elements = comma == seen.LastComma ? seen.Commas : seen.Commas - 1;
        if (count > _scanned)
        {
            // Behind a comma all begins again.
            this = new PieceScanner();
            return elements;
        }

        _scanned -= count;
        Commas -= elements;
        LastComma = LastComma > comma ? LastComma - count : NotFound;
        CommaBefore = NotFound;
        return elements;
    }

    // The scan goes on, but without the bytes and commas so far. The result is how many bytes those are.
    public int Forget()
    {
        int count = _scanned;
        _scanned = 0;
        Commas = 0;
        LastComma = NotFound;
        CommaBefore = NotFound;
        return count;
    }

    // How many bytes in whole blocks go on with a string. Most of a large document can be one.
    private static int CountText(ReadOnlySpan<byte> bytes)
    {
        int end = bytes.IndexOfAny((byte)'"', (byte)'\\');
        return (end < 0 ? bytes.Length : end) & -ByteBlock.Length;
    }

    // True in the middle of a string, where there is nothing to find.
    private bool Scan(ByteBlock block)
    {
        if (_inString != 0 && (block.Quotes | block.Backslashes | _isNextEscaped) == 0)
            return true;
        ulong quotes = block.Quotes & ~TextMasks.FindEscaped(block.Backslashes, ref _isNextEscaped);
        ulong strings = TextMasks.Toggle(quotes) ^ _inString;
        _inString = (ulong)((long)strings >> 63);
        block.FindTokens(~strings, out _, out ulong commas, out _, out ulong brackets, out ulong opens, out _);
        while (true)
        {
            // Up to the next bracket all is at the same depth.
            ulong part = brackets ^ (brackets - 1);
            if (_depth == 0)
                Keep(commas & part);
            if (brackets == 0)
                return false;
            commas &= ~part;
            if ((opens & brackets & (0 - brackets)) != 0)
            {
                _depth++;
            }
            else if (_depth-- == 0)
            {
                End = _scanned + BitOperations.TrailingZeroCount(brackets);
                return false;
            }

            brackets &= brackets - 1;
        }
    }

    private void Keep(ulong commas)
    {
        if (commas == 0)
            return;
        Commas += BitOperations.PopCount(commas);
        int last = 63 - BitOperations.LeadingZeroCount(commas);
        ulong others = commas ^ 1UL << last;
        CommaBefore = others == 0 ? LastComma : _scanned + 63 - BitOperations.LeadingZeroCount(others);
        LastComma = _scanned + last;
    }
}
