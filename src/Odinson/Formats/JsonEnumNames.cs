using System.ComponentModel;
using System.Numerics;
using System.Text;

namespace Odinson.Formats;

/// <summary>For generated code: the names and values of an enum that JSON holds by name.</summary>
/// <remarks>An enum with <see cref="FlagsAttribute"/> has the values with the most bits first, and otherwise they go up. The
/// order says which name stands for a value, and which names stand for a value that has none.</remarks>
[EditorBrowsable(EditorBrowsableState.Never)]
public readonly ref struct JsonEnumNames
{
    private const int MostInLoop = 32;

    private readonly ReadOnlySpan<byte> _text;
    private readonly ReadOnlySpan<int> _ends;
    private readonly ReadOnlySpan<ulong> _values;

    /// <summary>Creates it over data of the program.</summary>
    /// <param name="text">The names, one after the other.</param>
    /// <param name="ends">Where each one ends, or the complement of it for a name that is not found in another case.</param>
    /// <param name="values">Their values. A negative one has all its upper bits set.</param>
    /// <param name="maximum">The highest value of the integer under the enum.</param>
    /// <param name="isSigned">Whether that integer can be negative.</param>
    /// <param name="canCombine">Whether several names may stand for one value.</param>
    public JsonEnumNames(ReadOnlySpan<byte> text, ReadOnlySpan<int> ends, ReadOnlySpan<ulong> values, ulong maximum, bool isSigned, bool canCombine)
    {
        _text = text;
        _ends = ends;
        _values = values;
        Maximum = maximum;
        IsSigned = isSigned;
        CanCombine = canCombine;
    }

    internal int Count => _values.Length;

    internal ulong Maximum { get; }

    internal bool IsSigned { get; }

    internal bool CanCombine { get; }

    internal ulong ValueAt(int index) => _values[index];

    internal ReadOnlySpan<byte> NameAt(int index) => _text[(index == 0 ? 0 : EndAt(index - 1))..EndAt(index)];

    // Where to start looking for the first name of a value: at the name itself if it is easily found, and at the end if there is none.
    internal int StartOf(ulong value)
    {
        // With flags, the values are in another order.
        ReadOnlySpan<ulong> values = _values;
        if (!CanCombine && !values.IsEmpty)
        {
            // Mostly they go up one by one, so the value itself says where it is. A second name for it comes later.
            ulong guess = value - values[0];
            if (guess < (ulong)values.Length && values[(int)guess] == value && (guess == 0 || values[(int)guess - 1] != value))
                return (int)guess;
        }

        // For a few values, a vector search takes longer to start than going through them.
        if (values.Length <= MostInLoop)
            return 0;
        int index = values.IndexOf(value);
        return index < 0 ? values.Length : index;
    }

    internal bool TryFind(ReadOnlySpan<byte> name, out ulong value)
    {
        int start = 0;
        for (int i = 0; i < _values.Length; i++)
        {
            int end = EndAt(i);
            if (end - start == name.Length && _text[start..end].SequenceEqual(name))
            {
                value = _values[i];
                return true;
            }

            start = end;
        }

        value = 0;
        return false;
    }

    // The same at once. At each place stands the number of a name, from 1, or 0 for none. A name whose place is taken stands at the
    // next free one.
    internal bool TryFind(ReadOnlySpan<byte> name, ReadOnlySpan<ushort> places, ulong multiplier, out ulong value)
    {
        int place = NameHash.PlaceOf(name, multiplier, BitOperations.LeadingZeroCount((ulong)places.Length) + 1);
        for (int number; (number = places[place]) != 0; place = (place + 1) & (places.Length - 1))
        {
            if (NameAt(number - 1).SequenceEqual(name))
            {
                value = _values[number - 1];
                return true;
            }
        }

        value = 0;
        return false;
    }

    internal bool TryFindInAnyCase(ReadOnlySpan<byte> name, out ulong value)
    {
        for (int i = 0; i < _values.Length; i++)
        {
            if (_ends[i] >= 0 && EqualsInAnyCase(NameAt(i), name))
            {
                value = _values[i];
                return true;
            }
        }

        value = 0;
        return false;
    }

    private int EndAt(int index) => _ends[index] < 0 ? ~_ends[index] : _ends[index];

    // No letter outside ASCII is the same as one inside it.
    private static bool EqualsInAnyCase(ReadOnlySpan<byte> left, ReadOnlySpan<byte> right) =>
        Ascii.IsValid(left)
            ? Ascii.EqualsIgnoreCase(left, right)
            : string.Equals(Encoding.UTF8.GetString(left), Encoding.UTF8.GetString(right), StringComparison.OrdinalIgnoreCase);
}
