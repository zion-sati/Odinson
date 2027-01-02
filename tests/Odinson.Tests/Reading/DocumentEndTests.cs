using System.Text;
using Odinson.Tests.Generation;

namespace Odinson.Tests.Reading;

// The reader looks at many bytes at once. None of them may be behind the document: here the next one can't be read at all.
public sealed class DocumentEndTests
{
    [Fact]
    public void NothingBehindADocumentIsRead()
    {
        // Windows has no mmap, and the code is the same there.
        if (OperatingSystem.IsWindows())
            return;
        using var area = new EndedMemory();
        foreach (string document in Documents())
        {
            byte[] json = Encoding.UTF8.GetBytes(document);
            for (int length = 0; length <= json.Length; length++)
            {
                Span<byte> atEnd = area.Last(length);
                json.AsSpan(0, length).CopyTo(atEnd);
                bool isRead = JsonExtensions.TryFromJson<Sought>(atEnd, out _, out JsonError error, out int position);
                Assert.Equal(JsonExtensions.TryFromJson<Sought>(json.AsSpan(0, length), out _, out JsonError expected, out int expectedPosition), isRead);
                Assert.Equal((expected, expectedPosition), (error, position));
            }
        }
    }

    private static IEnumerable<string> Documents()
    {
        string[] names = ["id", "text", "inner", "a", "a name of more than sixteen bytes", "q\\\"q", "日本"];
        string[] values = ["1", "-1.25e+10", "true", "null", "\"\"", "\"a text of more than sixteen bytes\"", "\"日本語の文章が続きます、とても長い文です\"", "\"\\u3042\\n\"", "{\"id\":2,\"b\":[1,{}]}", "[[],{\"text\":\"\"}]"];
        foreach (string between in new[] { "", " ", "\n  ", "\n" + new string(' ', 14), "\r\n" + new string(' ', 24), "\n" + new string(' ', 33) })
        {
            foreach (string name in names)
            {
                foreach (string value in values)
                    yield return $"{{{between}\"id\":7,{between}\"{name}\":{value},{between}\"text\": \"t\"}}";
            }
        }
    }
}
