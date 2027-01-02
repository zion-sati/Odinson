namespace Odinson.Reading;

// Names the value that stands at the end of a document's valid beginning, such as $.Lines[3].Price. Every program that reads
// contains this, so it uses nothing that is large in a small one, such as StringBuilder or interpolated strings.
internal static class JsonPath
{
    private const int InObject = -1;

    // What a level holds for a member: its name begins at FirstName - level.
    private const int FirstName = -2;

    // The first element of an outermost array has the index first.
    public static string Find(ReadOnlySpan<byte> before, int first = 0)
    {
        // For each open object or array: the element's index, InObject, or where the member's name begins.
        var levels = new int[8];
        int depth = 0;
        bool atName = false;
        for (int i = 0; i < before.Length; i++)
        {
            switch (before[i])
            {
                case (byte)'"':
                    int start = i + 1;
                    i = StringScanner.FindEnd(before, start, out _, out JsonError error);
                    if (error != JsonError.None)
                        return Describe(before, levels.AsSpan(0, depth));
                    if (atName)
                        levels[depth - 1] = FirstName - start;
                    atName = false;
                    break;
                case (byte)'{' or (byte)'[':
                    if (depth == levels.Length)
                        Array.Resize(ref levels, depth * 2);
                    atName = before[i] == (byte)'{';
                    levels[depth] = atName ? InObject : depth == 0 ? first : 0;
                    depth++;
                    break;
                case (byte)',':
                    ref int level = ref levels[depth - 1];
                    atName = level < 0;
                    level = atName ? InObject : level + 1;
                    break;
                case (byte)'}' or (byte)']':
                    depth--;
                    break;
            }
        }

        return Describe(before, levels.AsSpan(0, depth));
    }

    private static string Describe(ReadOnlySpan<byte> before, ReadOnlySpan<int> levels)
    {
        var parts = new string[levels.Length + 1];
        parts[0] = "$";
        for (int i = 0; i < levels.Length; i++)
        {
            parts[i + 1] = levels[i] switch
            {
                InObject => "",
                < InObject => DescribeName(before, FirstName - levels[i]),
                _ => string.Concat("[", ((uint)levels[i]).ToString(), "]"),
            };
        }

        return string.Concat(parts);
    }

    private static string DescribeName(ReadOnlySpan<byte> before, int start)
    {
        ReadOnlySpan<byte> raw = before[start..StringScanner.FindEnd(before, start, out TextTraits traits, out _)];
        // An invalid name is still worth showing as it stands.
        if (!TextDecoder.TryGetString(raw, traits, out string name))
            name = TextDecoder.GetValidString(raw);
        foreach (char character in name)
        {
            if (" .'\"/[]()\t\n\r\f\b\\".Contains(character))
                return string.Concat("['", name, "']");
        }

        return string.Concat(".", name);
    }
}
