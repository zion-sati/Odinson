namespace Odinson.Tests.Documentation;

// A block of C# on a page, with what the page says that it prints or, from a comment before it, the file that it is from or
// that it is what the generator writes for the page's first block.
public sealed record CodeBlock(string Page, int Line, string Code, string? Output, string? File, bool IsGenerated)
{
    private const string FileMark = "<!-- samples/";
    private const string GeneratedMark = "<!-- generated -->";

    // Which are in C# 15.
    public bool NeedsClosedClasses => Code.Contains("closed partial", StringComparison.Ordinal);

    public static IEnumerable<CodeBlock> In(string path)
    {
        string[] lines = System.IO.File.ReadAllLines(path);
        for (int i = 0; i < lines.Length; i++)
        {
            if (lines[i] != "```csharp")
                continue;
            int start = i;
            string code = Take(lines, ref i);
            string? output = null;
            if (i + 2 < lines.Length && lines[i + 1].Length == 0 && lines[i + 2] == "```text")
            {
                i += 2;
                output = Take(lines, ref i);
            }

            string before = start > 0 ? lines[start - 1] : string.Empty;
            string? file = before.StartsWith(FileMark, StringComparison.Ordinal) ? before["<!-- ".Length..^" -->".Length] : null;
            yield return new CodeBlock(Path.GetFileName(path), start + 1, code, output, file, before == GeneratedMark);
        }
    }

    // How the test is shown.
    public override string ToString() => $"{Page}:{Line}";

    // From the line that opens the block to the one that closes it.
    private static string Take(string[] lines, ref int i)
    {
        int start = i + 1;
        i = Array.IndexOf(lines, "```", start);
        return string.Join('\n', lines[start..i]);
    }
}
