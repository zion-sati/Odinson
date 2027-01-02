using System.Text.Json.Serialization;
using Odinson.Tests.Generation;

[assembly: Json(typeof(Dictionary<DayOfWeek, List<Odinson.Tests.Streams.PiecedLine>>))]
[assembly: Json(typeof(Dictionary<string, Odinson.Tests.Streams.PiecedLine>))]

namespace Odinson.Tests.Streams;

// Each way to leave a member out, as each puts the commas in its own way.
[Json(DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
public sealed partial class Parted
{
    public List<int>? Numbers { get; set; }
    public int? Count { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public PiecedPlace Place { get; set; }

    public Parted? Inner { get; set; }
    public Dictionary<long, PiecedPlace?>? ByNumber { get; set; }
    public double Value { get; set; }
    public PiecedLine[]? Lines { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonAny>? Rest { get; set; }
}

[Json(UseRelaxedEscaping = true)]
public sealed partial record PartedText(string Title, List<string> Texts, Dictionary<string, List<string>> ByName);

// What can be read from once only.
[Json]
public sealed partial class PartedOnce
{
    public string? Title { get; set; }
    public IEnumerable<int>? First { get; set; }
    public List<int>? Middle { get; set; }
    public IEnumerable<int>? Last { get; set; }
}

[JsonConverter(typeof(Converter))]
public sealed class CountedText(string text)
{
    public int Reads { get; private set; }

    internal static class Converter
    {
        public static CountedText Read(ref JsonReader reader) => new(reader.GetString()!);

        public static void Write(ref JsonWriter writer, CountedText value)
        {
            value.Reads++;
            writer.WriteString(value.Text);
        }
    }

    private string Text => text;
}

[Json]
public sealed partial record PartedWithConverter(CountedText Text, List<int> Numbers);

[Json]
public sealed partial record PartedWithConverters(List<CountedText>? Texts, Dictionary<string, CountedText>? ByName);

[Json]
public sealed partial class PartedByIdentity
{
    public HashSet<string>? Texts { get; set; }
    public Dictionary<string, int>? ByKey { get; set; }
}
