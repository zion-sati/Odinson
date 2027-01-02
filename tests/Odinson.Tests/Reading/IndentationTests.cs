using System.Text;
using Odinson.Reading;
using Odinson.Tests.Generation;

namespace Odinson.Tests.Reading;

// White space is passed over many bytes at a time, and members are expected in their order after it.
public sealed class IndentationTests
{
    [Fact]
    public void WhiteSpaceOfEveryLengthEndsWhereItEnds()
    {
        // Windows has no mmap, and the code is the same there.
        using EndedMemory? area = OperatingSystem.IsWindows() ? null : new EndedMemory();
        foreach (string start in new[] { "", "\n", "\r\n", "\n\n", " \n\t", "\t" })
        {
            for (int spaces = 0; spaces <= 70; spaces++)
            {
                foreach (string rest in new[] { "", "\"", "\0 ", "\u001F", "}" + new string(' ', 40), "\n  1", "é", "\v" })
                {
                    byte[] text = Encoding.UTF8.GetBytes(start + new string(' ', spaces) + rest);
                    Span<byte> atEnd = area is null ? text : area.Last(text.Length);
                    text.CopyTo(atEnd);
                    for (int from = 0; from <= text.Length; from++)
                    {
                        int expected = from;
                        while (expected < text.Length && text[expected] is (byte)' ' or (byte)'\n' or (byte)'\r' or (byte)'\t')
                            expected++;
                        int position = from;
                        int next = WhiteSpace.Skip(atEnd, ref position);
                        Assert.Equal((expected, expected == text.Length ? -1 : text[expected]), (position, next));
                    }
                }
            }
        }
    }

    [Fact]
    public void MembersInAnyOrderAreReadWithAnyIndentation()
    {
        // > stands for a line's start, < for the one before a closing bracket, and ~ for what follows a colon.
        string[] members = ["\"id\":~7", "\"text\":~\"t\"", "\"inner\":~{>\"text\":~\"u\",>\"id\":~8<}", "\"Id\":~3", "\"other\":~[>{>\"id\":~1<},>false<]"];
        int[][] orders = [[0, 1, 2], [2, 1, 0], [1, 0, 2], [0, 3, 1, 4, 2], [4, 0, 1, 3, 2], [0, 0, 1, 2], [3, 4], []];
        foreach (string lineEnd in new[] { "", "\n", "\r\n" })
        {
            for (int width = 0; width <= 36; width++)
            {
                foreach (string colon in new[] { "", " ", "  ", "\n" })
                {
                    foreach (int[] order in orders)
                    {
                        string indentation = lineEnd + new string(' ', width);
                        string marked = "{>" + string.Join(",>", order.Select(index => members[index])) + "<}";
                        string indented = marked.Replace(">", indentation).Replace("<", lineEnd).Replace("~", colon);
                        string compact = marked.Replace(">", "").Replace("<", "").Replace("~", "");
                        Assert.Equal(Show(Sought.FromJson(compact)), Show(Sought.FromJson(Encoding.UTF8.GetBytes(indented))));
                    }
                }
            }
        }
    }

    // The sign stands before the byte that is wrong, and is taken out.
    [Theory]
    [InlineData("{\n  \"id\": 1,\n^,  \"text\": \"t\"}")]
    [InlineData("{\n  \"id\": 1,\n  \"text\" ^\"t\"}")]
    [InlineData("{\n  \"id\": 1,\n  \"text\": ^}")]
    [InlineData("{\n  \"id\": 1,\n  \"text: 1}^")]
    [InlineData("{\n  \"id\": 1,\n                                  ^}")]
    [InlineData("{\n  \"id\": 1\n                                  ^\"text\": \"t\"}")]
    public void WhatIsWrongAfterALinesEndIsFoundAtItsPlace(string marked)
    {
        Assert.False(JsonExtensions.TryFromJson<Sought>(Encoding.UTF8.GetBytes(marked.Replace("^", "")), out _, out _, out int position));
        Assert.Equal(marked.IndexOf('^'), position);
    }

    private static string Show(Sought? value) => value is null ? "null" : $"{value.id},{value.text},({Show(value.inner)})";
}
