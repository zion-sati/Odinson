using System.Globalization;
using System.Text;

namespace Odinson.Tests.Reading;

// Sixteen or eight digits are read at once while as many characters are left, and one by one at the document's end.
public sealed class IntegerLengthTests
{
    [Fact]
    public void AnIntegerOfEveryLengthIsReadAtEveryDistanceFromTheEnd()
    {
        for (int length = 1; length <= 24; length++)
        {
            foreach (string digits in (string[])[new('1', length), new('9', length), "12345678901234567890123456"[..length], "1" + new string('0', length - 1), new('0', length), "18446744073709551615"[..Math.Min(length, 20)], "18446744073709551616"[..Math.Min(length, 20)]])
            {
                for (int spaces = 0; spaces <= 34; spaces++)
                {
                    bool isRight = ulong.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out ulong expected) && (digits.Length == 1 || digits[0] != '0');
                    Assert.Equal(isRight, LongNumber.TryFromJson(Encoding.UTF8.GetBytes($"{{\"Value\":{digits}}}{new string(' ', spaces)}"), out LongNumber? read));
                    Assert.Equal(isRight ? expected : null, read?.Value);
                    Assert.False(LongNumber.TryFromJson(Encoding.UTF8.GetBytes($"{{\"Value\":{digits}"), out _));
                }
            }
        }
    }

    [Fact]
    public void AnythingElseEndsTheDigits()
    {
        byte[] start = [.. "{\"Value\":"u8];
        for (int length = 1; length <= 19; length++)
        {
            for (int other = 0; other < 256; other++)
            {
                if (other is >= '0' and <= '9' or '}' or ' ' or '\t' or '\n' or '\r')
                    continue;
                byte[] json = [.. start, .. "1234567890123456789"u8[..length], (byte)other, .. "55555555}"u8];
                Assert.False(LongNumber.TryFromJson(json, out _));
                json[start.Length + length] = (byte)'}';
                Assert.False(LongNumber.TryFromJson(json, out _));
                Assert.True(LongNumber.TryFromJson(json.AsSpan(0, start.Length + length + 1), out LongNumber? read));
                Assert.Equal(ulong.Parse("1234567890123456789"[..length], CultureInfo.InvariantCulture), read?.Value);
            }
        }
    }
}

[Json]
internal partial class LongNumber
{
    public ulong Value { get; set; }
}
