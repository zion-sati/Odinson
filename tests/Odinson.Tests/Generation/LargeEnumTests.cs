using System.Text;
using System.Text.Json.Serialization;
using Odinson.Formats;

namespace Odinson.Tests.Generation;

// Enums with so many names that the reader looks for one by its place. System.Text.Json says what is right.
public sealed class LargeEnumTests
{
    [Fact]
    public void EveryNameAndWhatIsAlmostOne()
    {
        EveryName<ManyPages>("ManyPages");
        EveryName<Scattered>("Scattered");
        EveryName<Powers>("Powers");
    }

    private static void EveryName<T>(string member) where T : struct, Enum
    {
        foreach (string name in Enum.GetNames<T>())
        {
            string changed = name[..^1] + (char)(name[^1] ^ 1);
            foreach (string text in new[] { name, name.ToLowerInvariant(), name.ToUpperInvariant(), $" {name} ", name + name[^1], name[..^1], name[1..], changed, $"{name},{name}", $"\\u{(int)name[0]:x4}{name[1..]}" })
            {
                Judge.Read<LargeEnums>($$"""{"{{member}}":"{{text}}"}""");
                Judge.Read<LargeEnums>($$$"""{"By{{{member}}}":{"{{{text}}}":1}}""");
            }
        }
    }

    [Theory]
    [InlineData("two words")]
    [InlineData("TWO WORDS")]
    [InlineData("a")]
    [InlineData("A")]
    [InlineData("é")]
    [InlineData("É")]
    [InlineData("the same start, one middle and the same end")]
    [InlineData("the same start, two middle and the same end")]
    [InlineData("the same start, xxx middle and the same end")]
    [InlineData("SharedFirst")]
    [InlineData("SharedSecond")]
    [InlineData("")]
    public void NamesOfTheirOwn(string text)
    {
        Judge.Read<LargeEnums>($$"""{"OwnNames":"{{text}}"}""");
        Judge.Read<LargeEnums>($$$"""{"ByOwnNames":{"{{{text}}}":1}}""");
    }

    [Fact]
    public void EveryValueIsWrittenAsInTheReference()
    {
        for (int i = -5; i < 140; i++)
            Judge.Write(new LargeEnums { ManyPages = (ManyPages)i, OwnNames = (OwnNames)i, Powers = (Powers)i, Scattered = (Scattered)i, ByManyPages = new() { [(ManyPages)i] = 1 } });
        foreach (Scattered value in Enum.GetValues<Scattered>())
            Judge.Write(new LargeEnums { Scattered = value, ByScattered = new() { [value] = 1, [value + 1] = 2 } });
        foreach (Powers value in Enum.GetValues<Powers>())
            Judge.Write(new LargeEnums { Powers = value | Powers.P3, ByPowers = new() { [value] = 1 } });
    }

    // After a gap, the second name for 2 stands where the value itself points.
    [Fact]
    public void TheFirstNameOfAValueIsWrittenAfterAGapToo()
    {
        for (int i = -1; i < 6; i++)
            Judge.Write(new Gaps { Gap = (Gap)i });
    }

    // What a program built with an earlier version passes: no places.
    [Fact]
    public void WithoutPlacesTheSameIsFound()
    {
        ReadOnlySpan<byte> text = "OneTwoThreeTwo"u8;
        ReadOnlySpan<int> ends = [3, 6, 11, 14];
        ReadOnlySpan<ulong> values = [1, 2, 3, 4];
        var before = new JsonEnumNames(text, ends, values, int.MaxValue, isSigned: true, canCombine: false);
        foreach (string name in new[] { "One", "Two", "Three", "Four", "one", "" })
        {
            bool isFound = before.TryFind(Encoding.UTF8.GetBytes(name), out ulong value);
            Assert.Equal(name switch { "One" => (true, 1UL), "Two" => (true, 2UL), "Three" => (true, 3UL), _ => (false, 0UL) }, (isFound, value));
        }
    }

    // A program holds places that were worked out when it was built. Another result here would make it lose its names.
    [Theory]
    [InlineData("", 0UL)]
    [InlineData("a", 0xF82468848C189011UL)]
    [InlineData("ab", 0xCDD59BBDF3D611D0UL)]
    [InlineData("abc", 0x6C0D1576D14313F7UL)]
    [InlineData("abcd", 0xB813744932A81BD1UL)]
    [InlineData("abcdefg", 0xD2D16B4749D8C81BUL)]
    [InlineData("abcdefgh", 0x7A3EA0F7F085CF6BUL)]
    [InlineData("abcdefghi", 0x1E7832C233A8CFB6UL)]
    [InlineData("a name of more than sixteen bytes", 0xA6F234F001CFEEB9UL)]
    [InlineData("é", 0x11FAD07D25EF165DUL)]
    public void TheHashNeverChanges(string name, ulong expected) => Assert.Equal(expected, NameHash.Mix(Encoding.UTF8.GetBytes(name)));

    [Theory]
    [InlineData(0UL, 1794984045769886575UL, 60, 0)]
    [InlineData(724UL, 1794984045769886575UL, 58, 28)]
    [InlineData(18446744073709551615UL, 1794984045769886575UL, 58, 57)]
    [InlineData(9223372036854775808UL, 10346034117385188871UL, 56, 128)]
    [InlineData(123456789012345UL, 10346034117385188871UL, 48, 34175)]
    public void TheirPlacesNeverChangeEither(ulong value, ulong multiplier, int shift, int expected) => Assert.Equal(expected, NameHash.PlaceOf(value, multiplier, shift));
}

// Names that share their start and differ in the last bytes.
[JsonConverter(typeof(JsonStringEnumConverter<ManyPages>))]
public enum ManyPages
{
    SettingsPage000, SettingsPage001, SettingsPage002, SettingsPage003, SettingsPage004, SettingsPage005, SettingsPage006, SettingsPage007,
    SettingsPage008, SettingsPage009, SettingsPage010, SettingsPage011, SettingsPage012, SettingsPage013, SettingsPage014, SettingsPage015,
    SettingsPage016, SettingsPage017, SettingsPage018, SettingsPage019, SettingsPage020, SettingsPage021, SettingsPage022, SettingsPage023,
    SettingsPage024, SettingsPage025, SettingsPage026, SettingsPage027, SettingsPage028, SettingsPage029, SettingsPage030, SettingsPage031,
    SettingsPage032, SettingsPage033, SettingsPage034, SettingsPage035, SettingsPage036, SettingsPage037, SettingsPage038, SettingsPage039,
    SettingsPage040, SettingsPage041, SettingsPage042, SettingsPage043, SettingsPage044, SettingsPage045, SettingsPage046, SettingsPage047,
    SettingsPage048, SettingsPage049, SettingsPage050, SettingsPage051, SettingsPage052, SettingsPage053, SettingsPage054, SettingsPage055,
    SettingsPage056, SettingsPage057, SettingsPage058, SettingsPage059, SettingsPage060, SettingsPage061, SettingsPage062, SettingsPage063,
    SettingsPage064, SettingsPage065, SettingsPage066, SettingsPage067, SettingsPage068, SettingsPage069, SettingsPage070, SettingsPage071,
    SettingsPage072, SettingsPage073, SettingsPage074, SettingsPage075, SettingsPage076, SettingsPage077, SettingsPage078, SettingsPage079,
    SettingsPage080, SettingsPage081, SettingsPage082, SettingsPage083, SettingsPage084, SettingsPage085, SettingsPage086, SettingsPage087,
    SettingsPage088, SettingsPage089, SettingsPage090, SettingsPage091, SettingsPage092, SettingsPage093, SettingsPage094, SettingsPage095,
    SettingsPage096, SettingsPage097, SettingsPage098, SettingsPage099, SettingsPage100, SettingsPage101, SettingsPage102, SettingsPage103,
    SettingsPage104, SettingsPage105, SettingsPage106, SettingsPage107, SettingsPage108, SettingsPage109, SettingsPage110, SettingsPage111,
    SettingsPage112, SettingsPage113, SettingsPage114, SettingsPage115, SettingsPage116, SettingsPage117, SettingsPage118, SettingsPage119,
    SettingsPage120, SettingsPage121, SettingsPage122, SettingsPage123, SettingsPage124, SettingsPage125, SettingsPage126, SettingsPage127,
    SettingsPage128, SettingsPage129,
}

// Names of every length, and values far apart on both sides of 0.
[JsonConverter(typeof(JsonStringEnumConverter<Scattered>))]
public enum Scattered : long
{
    B = 1000003, CC = -4000012, DDD_ = 9000027, EEEE = -16000048, FFFFF = 25000075, GGGGGG_ = -36000108, HHHHHHH = 49000147, IIIIIIII = -64000192,
    JJJJJJJJJ_ = 81000243, KKKKKKKKKK = -100000300, LLLLLLLLLLL = 121000363, MMMMMMMMMMMM_ = -144000432, NNNNNNNNNNNNN = 169000507,
    OOOOOOOOOOOOOO = -196000588, PPPPPPPPPPPPPPP_ = 225000675, QQQQQQQQQQQQQQQQ = -256000768, RRRRRRRRRRRRRRRRR = 289000867,
    SSSSSSSSSSSSSSSSSS_ = -324000972, TTTTTTTTTTTTTTTTTTT = 361001083, UUUUUUUUUUUUUUUUUUUU = -400001200, VVVVVVVVVVVVVVVVVVVVV_ = 441001323,
    WWWWWWWWWWWWWWWWWWWWWW = -484001452, XXXXXXXXXXXXXXXXXXXXXXX = 529001587, YYYYYYYYYYYYYYYYYYYYYYYY_ = -576001728,
    ZZZZZZZZZZZZZZZZZZZZZZZZZ = 625001875, AAAAAAAAAAAAAAAAAAAAAAAAAA = -676002028, BBBBBBBBBBBBBBBBBBBBBBBBBBB_ = 729002187,
    CCCCCCCCCCCCCCCCCCCCCCCCCCCC = -784002352, DDDDDDDDDDDDDDDDDDDDDDDDDDDDD = 841002523, EEEEEEEEEEEEEEEEEEEEEEEEEEEEEE_ = -900002700,
    FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF = 961002883, GGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGG = -1024003072, HHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHH_ = 1089003267,
    IIIIIIIIIIIIIIIIIIIIIIIIIIIIIIIIII = -1156003468, JJJJJJJJJJJJJJJJJJJJJJJJJJJJJJJJJJJ = 1225003675,
    KKKKKKKKKKKKKKKKKKKKKKKKKKKKKKKKKKKK_ = -1296003888, LLLLLLLLLLLLLLLLLLLLLLLLLLLLLLLLLLLLL = 1369004107,
    MMMMMMMMMMMMMMMMMMMMMMMMMMMMMMMMMMMMMM = -1444004332, NNNNNNNNNNNNNNNNNNNNNNNNNNNNNNNNNNNNNNN_ = 1521004563,
    OOOOOOOOOOOOOOOOOOOOOOOOOOOOOOOOOOOOOOOO = -1600004800,
    Lowest = long.MinValue,
    Highest = long.MaxValue,
}

[JsonConverter(typeof(JsonStringEnumConverter<Powers>))]
[Flags]
public enum Powers : uint
{
    None = 0,
    P0 = 1U << 0, P1 = 1U << 1, P2 = 1U << 2, P3 = 1U << 3, P4 = 1U << 4, P5 = 1U << 5, P6 = 1U << 6, P7 = 1U << 7, P8 = 1U << 8, P9 = 1U << 9,
    P10 = 1U << 10, P11 = 1U << 11, P12 = 1U << 12, P13 = 1U << 13, P14 = 1U << 14, P15 = 1U << 15, P16 = 1U << 16, P17 = 1U << 17, P18 = 1U << 18,
    P19 = 1U << 19, P20 = 1U << 20, P21 = 1U << 21, P22 = 1U << 22, P23 = 1U << 23, P24 = 1U << 24, P25 = 1U << 25, P26 = 1U << 26, P27 = 1U << 27,
    P28 = 1U << 28, P29 = 1U << 29, P30 = 1U << 30, P31 = 1U << 31,
    Low = P0 | P1 | P2,
}

[JsonConverter(typeof(JsonStringEnumConverter<OwnNames>))]
public enum OwnNames
{
    Zero,
    [JsonStringEnumMemberName("two words")]
    Two,
    A,
    É,
    [JsonStringEnumMemberName("the same start, one middle and the same end")]
    LongOne,
    [JsonStringEnumMemberName("the same start, two middle and the same end")]
    LongTwo,
    SharedFirst = 10,
    SharedSecond = 10,
    AfterShared,
    Last = 120,
}

[JsonConverter(typeof(JsonStringEnumConverter<Gap>))]
public enum Gap
{
    None = 0,
    First = 2,
    Second = 2,
    Other = 4,
}

[Json]
public sealed partial class Gaps
{
    public Gap Gap { get; set; }
}

[Json]
public sealed partial class LargeEnums
{
    public ManyPages ManyPages { get; set; }

    public Scattered Scattered { get; set; }

    public Powers Powers { get; set; }

    public OwnNames OwnNames { get; set; }

    public Dictionary<ManyPages, int>? ByManyPages { get; set; }

    public Dictionary<Scattered, int>? ByScattered { get; set; }

    public Dictionary<Powers, int>? ByPowers { get; set; }

    public Dictionary<OwnNames, int>? ByOwnNames { get; set; }
}
