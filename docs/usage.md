# Using Odinson

How to do each thing, with a short program for it. Every program on this page is complete:
paste it into the `Program.cs` of a console app that has the package, and it prints what
stands below it.

```
dotnet new console
dotnet add package Odinson
```

Odinson needs .NET 10 or later, and C# 13 or later.

| On this page | |
| --- | --- |
| **The basics** | [Your first type](#your-first-type)<br>[Reading](#reading)<br>[Writing](#writing)<br>[Async](#async)<br>[Long arrays and JSON lines](#long-arrays-and-json-lines)<br>[Errors](#errors) |
| **Members** | [Names](#names)<br>[Leaving members out](#leaving-members-out)<br>[Constructors, required and init](#constructors-required-and-init)<br>[Null and missing members](#null-and-missing-members) |
| **Values** | [Collections and dictionaries](#collections-and-dictionaries)<br>[Your own formats](#your-own-formats)<br>[Enums by name](#enums-by-name)<br>[Numbers in strings](#numbers-in-strings)<br>[JSON you don't know](#json-you-dont-know) |
| **Types** | [Nested types and base classes](#nested-types-and-base-classes)<br>[Generic types and types of other libraries](#generic-types-and-types-of-other-libraries)<br>[Objects that contain themselves](#objects-that-contain-themselves)<br>[Derived types](#derived-types) |
| **Your app** | [Plug Odinson into a server](#plug-odinson-into-a-server)<br>[ASP.NET Core](#aspnet-core)<br>[HttpClient](#httpclient)<br>[Native AOT and trimming](#native-aot-and-trimming) |

Other pages:

- [Moving from System.Text.Json](from-system-text-json.md)
- [API and compiler messages](reference.md)
- [Samples](../samples), projects to run
- [The design](design.md)

## Your first type

Mark a type with `[Json]` and make it `partial`. Odinson then adds the methods that read
and write it.

```csharp
using Odinson;

Order? order = Order.FromJson("""{"Id":7,"Customer":"Ada","Total":12.50}""");
Console.WriteLine(order!.Customer);
Console.WriteLine(order.ToJson());

[Json]
public partial record Order(int Id, string Customer, decimal Total);
```

```text
Ada
{"Id":7,"Customer":"Ada","Total":12.50}
```

Classes, records, structs and record structs work, also inside other types. If the type is
inside another one, that one must be `partial` too. A type that can't be `partial` goes
[in a list](#generic-types-and-types-of-other-libraries).

## Reading

`FromJson` takes text, bytes or a stream. JSON usually arrives as UTF-8 bytes. Give Odinson
those: it reads them where they are, while text has to be converted first.

```csharp
using System.Buffers;
using System.Text;
using Odinson;

byte[] bytes = Encoding.UTF8.GetBytes("""{"X":1,"Y":2}""");

// An array, a part of one, and UTF-8 text in the source code.
Console.WriteLine(Point.FromJson(bytes));
Console.WriteLine(Point.FromJson(bytes.AsSpan()));
Console.WriteLine(Point.FromJson("""{"X":3,"Y":4}"""u8));

// Text.
Console.WriteLine(Point.FromJson("""{"X":5,"Y":6}"""));

// A stream, to its end. A file works the same: File.OpenRead("point.json").
using var stream = new MemoryStream(bytes);
Console.WriteLine(Point.FromJson(stream));

// Bytes in several pieces, as pipes and some network libraries hand them out.
Console.WriteLine(Point.FromJson(new ReadOnlySequence<byte>(bytes)));

// A whole array.
Point[]? points = Point.FromJsonArray("""[{"X":1,"Y":1},{"X":2,"Y":2}]"""u8);
Console.WriteLine(points!.Length);

[Json]
public readonly partial record struct Point(int X, int Y);
```

```text
Point { X = 1, Y = 2 }
Point { X = 1, Y = 2 }
Point { X = 3, Y = 4 }
Point { X = 5, Y = 6 }
Point { X = 1, Y = 2 }
Point { X = 1, Y = 2 }
2
```

## Writing

`ToJson` is the easiest and creates a string. If the JSON goes out as bytes, write it to
where it goes and skip the string.

```csharp
using System.Buffers;
using System.Text;
using Odinson;

var point = new Point(1, 2);

string text = point.ToJson();
byte[] bytes = point.ToJsonUtf8Bytes();
Console.WriteLine($"{text}, {bytes.Length} bytes");

// A buffer that grows. Reuse it, and writing allocates nothing.
var buffer = new ArrayBufferWriter<byte>();
point.WriteJson(buffer);
Console.WriteLine(Encoding.UTF8.GetString(buffer.WrittenSpan));

// Your own memory. False means that it is too small.
Span<byte> small = stackalloc byte[4];
Span<byte> large = stackalloc byte[64];
Console.WriteLine(point.TryWriteJson(small, out _));
Console.WriteLine(point.TryWriteJson(large, out int written) ? Encoding.UTF8.GetString(large[..written]) : "too small");

// A stream.
using var stream = new MemoryStream();
point.WriteJson(stream);
Console.WriteLine(stream.Length);

[Json]
public readonly partial record struct Point(int X, int Y);
```

```text
{"X":1,"Y":2}, 13 bytes
{"X":1,"Y":2}
False
{"X":1,"Y":2}
13
```

## Async

`FromJsonAsync` and `WriteJsonAsync` take a stream or a pipe, and a cancellation token if
you have one. While they wait for bytes, no thread is blocked.

```csharp
using System.IO.Pipelines;
using Odinson;

using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(30));
var stream = new MemoryStream();
await new Order(7, "Ada").WriteJsonAsync(stream, cancellation.Token);

stream.Position = 0;
Console.WriteLine(await Order.FromJsonAsync(stream, cancellation.Token));

// A pipe, for example the body of a request in ASP.NET Core.
var pipe = new Pipe();
await new Order(8, "Grace").WriteJsonAsync(pipe.Writer, cancellation.Token);
await pipe.Writer.CompleteAsync();
Console.WriteLine(await Order.FromJsonAsync(pipe.Reader, cancellation.Token));

[Json]
public partial record Order(int Id, string Customer);
```

```text
Order { Id = 7, Customer = Ada }
Order { Id = 8, Customer = Grace }
```

A document of up to 1 MB is in memory as a whole while it is read from a stream or written to
one. Of a larger one, the lists, dictionaries and other collections are read in pieces of about
1 MB and sent in parts of about 240 KB, those in objects inside the object too. Only the rest and
the largest single element must fit. All of this is so for `FromJson(Stream)` too, and
`WriteJson(Stream)` sends parts of about 16 KB. Three things to know:

- The object itself is still in memory, and it often takes more than its JSON. So reading saves up to
  the size of the JSON, while writing needs almost no memory besides the object. If you only want
  the elements one by one, use the next section.
- If writing a large document fails, some of its parts may have been sent already.
- Some documents are always held as a whole: an object with a list of
  [derived types](#derived-types) when it is read, one with `IgnoreCycles` when it is written, and
  in writing also one with an `IEnumerable<T>` that can be read only once, or a class with
  a converter, in its first 1 MB. Pipes hold the whole document too.

## Long arrays and JSON lines

`FromJsonArrayAsync` reads an array one element at a time. Only that element is in memory,
so the array can be longer than your memory. `WriteJsonArrayAsync` sends elements while you
produce them.

```csharp
using Odinson;

using var stream = new MemoryStream();
await Reading.WriteJsonArrayAsync(stream, Measure());

stream.Position = 0;
double sum = 0;
await foreach (Reading? reading in Reading.FromJsonArrayAsync(stream))
    sum += reading!.Value;
Console.WriteLine($"{stream.Length} bytes, sum {sum}");

static async IAsyncEnumerable<Reading?> Measure()
{
    for (int i = 0; i < 1000; i++)
    {
        if (i % 100 == 0)
            await Task.Yield();
        yield return new Reading("t1", i * 0.5);
    }
}

[Json]
public partial record Reading(string Sensor, double Value);
```

```text
28781 bytes, sum 249750
```

JSON lines, also called NDJSON or JSONL, are values without an array around them, usually
one on each line. Logs and exports often look like this, because one can append to them.

```csharp
using System.Text;
using Odinson;

Entry[] entries = [new("start", 1), new("stop", 2)];

using var stream = new MemoryStream();
await Entry.WriteJsonLinesAsync(stream, entries.ToAsyncEnumerable());
Console.Write(Encoding.UTF8.GetString(stream.ToArray()));

stream.Position = 0;
await foreach (Entry? entry in Entry.FromJsonLinesAsync(stream))
    Console.WriteLine(entry);

[Json]
public partial record Entry(string Event, int Second);
```

```text
{"Event":"start","Second":1}
{"Event":"stop","Second":2}
Entry { Event = start, Second = 1 }
Entry { Event = stop, Second = 2 }
```

If the next value isn't there yet, everything written so far goes out first. So a reader at
the other end sees each value as soon as it exists. Values that are already in memory go out
about 16 KB at a time. `ToAsyncEnumerable`, which turns a list or an array into what these
methods take, is part of .NET 10.

## Names

Names are compared and written exactly as you wrote them, unless the type
[ignores their case](#names-in-any-case). `PropertyNamingPolicy` changes
them for a whole type, and `[JsonPropertyName]` for one member. It comes from
`System.Text.Json.Serialization`, like all other attributes on this page except `[Json]`.

```csharp
using System.Text.Json.Serialization;
using Odinson;

Console.WriteLine(new User { FirstName = "Ada", Id = 1 }.ToJson());

[Json(PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower)]
public partial class User
{
    public string? FirstName { get; set; }

    [JsonPropertyName("_id")]
    [JsonPropertyOrder(-1)]
    public int Id { get; set; }
}
```

```text
{"_id":1,"first_name":"Ada"}
```

`PropertyNamingPolicy` can be `CamelCase`, `SnakeCaseLower`, `SnakeCaseUpper`, `KebabCaseLower` or
`KebabCaseUpper`. It counts for the type itself, not for the types of its members: give those
their own.

### Names in any case

`{"ID":1}` isn't read into `Id` or `id`, because names are compared exactly. Where the senders don't agree
on the case, let the type ignore it:

```csharp
using Odinson;

Console.WriteLine(Customer.FromJson("""{"ID":7,"firstname":"Ada"}""")!.ToJson());

[Json(PropertyNameCaseInsensitive = true)]
public partial class Customer
{
    public int Id { get; set; }
    public string? FirstName { get; set; }
}
```

```text
{"Id":7,"FirstName":"Ada"}
```

It finds what System.Text.Json finds with the option of the same name, and writing stays as it is.
It counts for the type itself, not for the types of its members. Two members whose names differ
only in case are an error when you build. Keys of dictionaries keep their case, and so do members that
the type [doesn't know](#json-you-dont-know) but keeps.

### The order

`[JsonPropertyOrder]` changes where a member is written. Without it, members come in the order
in which you declared them. Reading accepts any order.

## Leaving members out

Public properties take part. `[JsonIgnore]` takes one out, always or on a condition.
`[JsonInclude]` takes one in that isn't public, or a field.

```csharp
using System.Text.Json.Serialization;
using Odinson;

var account = Account.FromJson("""{"Name":"ada","Password":"secret","Visits":3}""")!;
Console.WriteLine(account.Password);
Console.WriteLine(account.ToJson());

[Json]
public partial class Account
{
    public string? Name { get; set; }

    // Read, but never written.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWriting)]
    public string? Password { get; set; }

    // Written only if it has a value.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Note { get; set; }

    // Neither read nor written.
    [JsonIgnore]
    public bool IsNew => Visits == 0;

    // Without the attribute, a field has no part in the JSON.
    [JsonInclude]
    public int Visits;
}
```

```text
secret
{"Name":"ada","Visits":3}
```

The conditions are `Always`, `WhenWriting`, `WhenReading`, `WhenWritingNull`,
`WhenWritingDefault` and `Never`.

To keep a member from ever getting a value from JSON, use plain `[JsonIgnore]`. `WhenReading` does
that for properties and fields, but not for a parameter of the constructor, such as one of a
record: the constructor needs a value for each, and takes the one in the JSON. That is as in
System.Text.Json.

### For all members of a type

`DefaultIgnoreCondition` leaves out every member that is null, without an attribute on each:

```csharp
using System.Text.Json.Serialization;
using Odinson;

Console.WriteLine(new Contact { Name = "Ada" }.ToJson());

[Json(DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
public partial class Contact
{
    public string? Name { get; set; }
    public string? Phone { get; set; }
    public int Calls { get; set; }

    // Its own condition comes first.
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Email { get; set; }
}
```

```text
{"Name":"Ada","Calls":0,"Email":null}
```

- `WhenWritingDefault` leaves out numbers that are 0 and `false` too.
- It is for the members of this type, inherited ones included. In System.Text.Json, the option
  of the same name covers every type at once. Here each type says it for itself, and a type
  that derives from this one does too.
- Values in a list or dictionary are always written, also null.
- Reading doesn't change.
- From .NET 11 on, `[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]` can stand on
  the type instead. It does the same in both libraries.

## Constructors, required and init

Odinson creates an object as you would: it calls the constructor with the values it read and
sets the other properties. If the type has several constructors, it takes the one that you
marked with `[JsonConstructor]`, else the one without parameters, else the only public one.
Each parameter needs a member with the same name, upper and lower case aside, and the same
type.

```csharp
using System.Text.Json;
using System.Text.Json.Serialization;
using Odinson;

Console.WriteLine(Range.FromJson("""{"Start":2,"Length":3}""")!.End);
Console.WriteLine(Book.FromJson("""{"Title":"Dune"}"""));

try
{
    Book.FromJson("""{"Pages":412}""");
}
catch (JsonException error)
{
    Console.WriteLine(error.Message);
}

[Json]
public partial class Range
{
    public Range() { }

    [JsonConstructor]
    public Range(int start, int length) => (Start, Length) = (start, length);

    public int Start { get; }

    public int Length { get; }

    [JsonIgnore]
    public int End => Start + Length;
}

[Json]
public partial record Book
{
    // The document must have it. [JsonRequired] does the same without C#'s keyword.
    public required string Title { get; init; }

    // If the document lacks it, it stays as it is here.
    public int Pages { get; init; } = 100;
}
```

```text
5
Book { Title = Dune, Pages = 100 }
The object lacks required members: Title. Path: $ | LineNumber: 0 | BytePositionInLine: 13.
```

## Null and missing members

| In the document | What you get |
| --- | --- |
| A member is missing | The property keeps the value the type gave it. A constructor parameter gets its default |
| `null` for a class, a string or a nullable value | `null` |
| `null` for a value such as `int` | An error |
| A member that the type doesn't have | Skipped. With `[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]` on the type, an error |
| `null` instead of the whole object | `null` from `FromJson`, which is why it returns `Order?`. An error for a struct |

C#'s annotations don't change this: `null` also reaches a `string` that isn't declared
`string?`, as in System.Text.Json. If that must not happen, check it after reading.

```csharp
using Odinson;

Console.WriteLine(Order.FromJson("null") is null);

Settings settings = Settings.FromJson("""{"Name":null,"Unknown":[1,2,3]}""")!;
Console.WriteLine($"{settings.Name ?? "null"}, {settings.Retries}, {settings.Timeout?.ToString() ?? "null"}");

[Json]
public partial record Order(int Id);

[Json]
public partial class Settings
{
    public string Name { get; set; } = "default";

    public int Retries { get; set; } = 3;

    public int? Timeout { get; set; }
}
```

```text
True
null, 3, null
```

## Collections and dictionaries

```csharp
using Odinson;

var basket = new Basket
{
    Items = [new("apple", 2), new("pear", 1)],
    Codes = ["A1", "B2"],
    Prices = new() { ["apple"] = 0.5m, ["pear"] = 0.75m },
    Matrix = [[1, 0], [0, 1]],
};
string json = basket.ToJson();
Console.WriteLine(json);
Console.WriteLine(Basket.FromJson(json)!.Prices["pear"]);

[Json]
public partial class Basket
{
    public List<Item> Items { get; set; } = [];

    public HashSet<string> Codes { get; set; } = [];

    public Dictionary<string, decimal> Prices { get; set; } = [];

    public int[][] Matrix { get; set; } = [];
}

[Json]
public partial record Item(string Name, int Count);
```

```text
{"Items":[{"Name":"apple","Count":2},{"Name":"pear","Count":1}],"Codes":["A1","B2"],"Prices":{"apple":0.5,"pear":0.75},"Matrix":[[1,0],[0,1]]}
0.75
```

What a member can be:

| Kind | Types |
| --- | --- |
| Values | `bool`, `char`, `string`, all integers from `sbyte` to `ulong`, `float`, `double`, `decimal`, enums (as numbers, or [by name](#enums-by-name)) |
| Of the system | `Guid`, `DateTime`, `DateTimeOffset`, `DateOnly`, `TimeOnly`, `TimeSpan`, `Uri`, `Version`, `byte[]` (as Base64) |
| Collections | `T[]`, `List<T>`, `IList<T>`, `ICollection<T>`, `IEnumerable<T>`, `IReadOnlyList<T>`, `IReadOnlyCollection<T>`, `HashSet<T>`, `ISet<T>`, `IReadOnlySet<T>` |
| Dictionaries | `Dictionary<K, V>`, `IDictionary<K, V>`, `IReadOnlyDictionary<K, V>` with a string, an integer or an enum as the key |
| Nullable values | `T?` of every value type here |
| Your own | Types with `[Json]`, types [in the list](#generic-types-and-types-of-other-libraries), and types with [a converter](#your-own-formats) |

They nest as deep as you like: a `Dictionary<string, List<Item[]>>` is fine. For anything
else the compiler reports [ODIN003](reference.md#compiler-messages).

A collection needs a setter to be read. If a property only has `{ get; } = []`, it is written
but not filled, and [ODIN009](reference.md#compiler-messages) tells you so.

## Your own formats

A converter reads and writes a type the way you want. It is a class with two static methods:

```csharp
using System.Net;
using System.Text.Json.Serialization;
using Odinson;

Weather weather = Weather.FromJson("""{"Station":"10.0.0.1","Now":-3.5,"Low":null}""")!;
Console.WriteLine(weather.Station.AddressFamily);
Console.WriteLine(weather.Now.Degrees);
Console.WriteLine(weather.ToJson());

[Json]
public partial record Weather(
    [property: JsonConverter(typeof(AddressConverter))] IPAddress Station,
    Celsius Now,
    Celsius? Low);

[JsonConverter(typeof(CelsiusConverter))]
public readonly record struct Celsius(double Degrees);

public static class CelsiusConverter
{
    public static Celsius Read(ref JsonReader reader) => new(reader.GetDouble());

    public static void Write(ref JsonWriter writer, Celsius value) => writer.WriteNumber(value.Degrees);
}

public static class AddressConverter
{
    public static IPAddress? Read(ref JsonReader reader) =>
        IPAddress.TryParse(reader.GetString(), out IPAddress? address) ? address : throw new FormatException("This is not an address.");

    public static void Write(ref JsonWriter writer, IPAddress value) => writer.WriteString(value.ToString());
}
```

```text
InterNetwork
-3.5
{"Station":"10.0.0.1","Now":-3.5,"Low":null}
```

Put `[JsonConverter]` on your type, and it counts everywhere: in lists, in dictionaries and in
every type with `[Json]`. Or put it on one member, for a type from another library or for a
second format. The member's own comes first.

You don't write commas, and `null` never reaches the converter of a class or of `Celsius?`.
The generated code calls the two methods directly, so your format is as fast as a built-in
one.

### Objects and arrays

`EnterObject` and `NextProperty` go through an object, `EnterArray` and `NextItem` through an
array. Each says whether there is something to read:

```csharp
using System.Text.Json;
using System.Text.Json.Serialization;
using Odinson;

Drawing drawing = Drawing.FromJson("""{"Path":{"closed":true,"xy":[0,0,3,4],"by":"me"}}""")!;
Console.WriteLine(drawing.Path!.Points.Count);
Console.WriteLine(drawing.ToJson());

try
{
    Drawing.FromJson("""{"Path":{"xy":[0,0,3]}}""");
}
catch (JsonException error)
{
    Console.WriteLine(error.Message);
}

[Json]
public partial record Drawing(Outline? Path);

[JsonConverter(typeof(OutlineConverter))]
public sealed record Outline(List<(int X, int Y)> Points, bool Closed);

public static class OutlineConverter
{
    public static Outline Read(ref JsonReader reader)
    {
        List<(int, int)> points = [];
        bool closed = false;
        for (bool more = reader.EnterObject(); more; more = reader.NextProperty())
        {
            ReadOnlySpan<byte> name = reader.GetPropertyName();
            if (name.SequenceEqual("xy"u8))
            {
                for (bool next = reader.EnterArray(); next; next = reader.NextItem())
                {
                    int x = reader.GetInt32();
                    if (!reader.NextItem()) throw new JsonException("A point has two numbers.");
                    points.Add((x, reader.GetInt32()));
                }
            }
            else if (name.SequenceEqual("closed"u8)) closed = reader.GetBoolean();
            else reader.SkipValue();
        }
        return new(points, closed);
    }

    public static void Write(ref JsonWriter writer, Outline value)
    {
        writer.WriteStartObject();
        writer.WritePropertyName("closed");
        writer.WriteBoolean(value.Closed);
        writer.WritePropertyName("xy");
        writer.WriteStartArray();
        foreach ((int x, int y) in value.Points)
        {
            writer.WriteNumber(x);
            writer.WriteNumber(y);
        }
        writer.WriteEndArray();
        writer.WriteEndObject();
    }
}
```

```text
2
{"Path":{"closed":true,"xy":[0,0,3,4]}}
A point has two numbers. Path: $.Path | LineNumber: 0 | BytePositionInLine: 8.
```

A converter must read exactly one value, so `SkipValue` what you don't need. It must also write
exactly one, or the call ends with an error. Throw a
`JsonException` for a value you can't use: Odinson adds where it was. For a value of a type
with `[Json]`, call `reader.GetValue<Order>()` and `writer.WriteValue(order)`.
[The reference](reference.md#in-a-converter) lists all methods.

## Enums by name

An enum is a number in JSON. `JsonStringEnumConverter` makes it a name:

```csharp
using System.Text.Json.Serialization;
using Odinson;

Ticket ticket = Ticket.FromJson("""{"Status":"in progress","Labels":"Bug, Urgent","Due":{"Monday":2}}""")!;
Console.WriteLine(ticket.Status);
Console.WriteLine(ticket.ToJson());
Console.WriteLine(Ticket.FromJson("""{"Status":"CLOSED"}""")!.Status);

[Json]
public partial record Ticket(Status Status, Labels Labels, Dictionary<DayOfWeek, int>? Due);

[JsonConverter(typeof(JsonStringEnumConverter<Status>))]
public enum Status
{
    Open,
    [JsonStringEnumMemberName("in progress")]
    InProgress,
    Closed,
}

[Flags, JsonConverter(typeof(JsonStringEnumConverter<Labels>))]
public enum Labels
{
    None = 0,
    Bug = 1,
    Urgent = 2,
}
```

```text
InProgress
{"Status":"in progress","Labels":"Bug, Urgent","Due":{"Monday":2}}
Closed
```

Put it on the enum, or on one member for an enum from a library. For all enums in a type's
members, set it on the type: `[Json(UseStringEnumConverter = true)]`. Only a converter on the
member itself comes before that. As in System.Text.Json:

- A name is found in any case. One from `[JsonStringEnumMemberName]` must match exactly.
- Numbers are read too, and a value without a name is written as its number.
- Keys of dictionaries are always names, with or without the attribute.

The names become part of your program when you build, so nothing looks them up at run time.

## Numbers in strings

`[JsonNumberHandling]` reads or writes numbers in quotes. Put it on a type for all its numbers,
or on one member:

```csharp
using System.Text.Json.Serialization;
using Odinson;

Quote quote = Quote.FromJson("""{"Id":"9007199254740993","Prices":["1.5",2],"Change":"NaN"}""")!;
Console.WriteLine(quote.Id);
Console.WriteLine(quote.ToJson());

[Json]
[JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
public partial class Quote
{
    [JsonNumberHandling(JsonNumberHandling.AllowReadingFromString | JsonNumberHandling.WriteAsString)]
    public long Id { get; set; }

    public List<decimal> Prices { get; set; } = [];

    [JsonNumberHandling(JsonNumberHandling.AllowNamedFloatingPointLiterals)]
    public double Change { get; set; }
}
```

```text
9007199254740993
{"Id":"9007199254740993","Prices":[1.5,2],"Change":"NaN"}
```

It reaches the numbers in a list, a set, an array or a dictionary's values, but not those in a
list of lists. A nested type has its own.

## JSON you don't know

`JsonAny` holds any JSON value. Use it as a member, or read a whole document into it:

```csharp
using System.Text.Json.Serialization;
using Odinson;

JsonAny value = JsonAny.FromJson("""{"user":{"name":"Ada","tags":["a","b"]},"score":1.50}""");
Console.WriteLine(value["user"]["name"].GetString());
Console.WriteLine(value["score"].GetDecimal());
foreach (JsonAny tag in value["user"]["tags"].Items)
    Console.WriteLine(tag);
if (!value.TryGetProperty("missing", out _))
    Console.WriteLine("not there");

Device device = Device.FromJson("""{"Name":"lamp","color":"red","level":{"max":5}}""")!;
Console.WriteLine(device.Others!["level"]["max"].GetInt32());
device.Others["on"] = JsonAny.From(true);
Console.WriteLine(device.ToJson());

[Json]
public partial class Device
{
    public string Name { get; set; } = "";

    [JsonExtensionData]
    public Dictionary<string, JsonAny>? Others { get; set; }
}
```

```text
Ada
1.50
a
b
not there
5
{"Name":"lamp","color":"red","level":{"max":5},"on":true}
```

- `Kind` says what it is. `Items` and `Properties` list what is inside.
- The `Get` methods throw a `JsonException` if the value is something else.
- `GetValue<Order>()` reads one of your own types from it, and `JsonAny.From(order)` does the
  opposite.
- It has all the methods that `[Json]` gives your types, so you can read a long stream of
  unknown JSON lines too.

A `JsonAny` is a copy of its own piece of the JSON, and what you take out of it is a part of
that copy. A property is found by reading from the start, so keep the ones you need again. If you
know what comes, use a `[Json]` type: it reads everything once and looks nothing up.

With `[JsonExtensionData]` the members that your type doesn't know are kept, and written again
after the others.

## Nested types and base classes

A member can have any type with `[Json]`, also the type itself. Members of base classes take
part. The base class doesn't need `[Json]`, unless you read or write it on its own.

```csharp
using Odinson;

Folder root = Folder.FromJson("""{"Name":"src","Folders":[{"Name":"tests","Folders":[]}]}""")!;
Console.WriteLine(root.Folders![0].Name);
Console.WriteLine(new Car { Wheels = 4, Doors = 5 }.ToJson());

[Json]
public partial record Folder(string Name, List<Folder>? Folders);

public class Vehicle
{
    public int Wheels { get; set; }
}

[Json]
public partial class Car : Vehicle
{
    public int Doors { get; set; }
}
```

```text
tests
{"Doors":5,"Wheels":4}
```

A member is read and written as its declared type, unless that type
[lists its derived types](#derived-types). More than 64 levels of nesting are an error.

## Generic types and types of other libraries

List a type that you can't mark with `[Json]`, in any file of your project. It gets the same
methods, and other types can have it as a member.

```csharp
using System.Text.Json.Serialization;
using Odinson;

[assembly: Json(typeof(Page<Order>))]
[assembly: Json(typeof(Page<string>))]
[assembly: Json(typeof(Address), PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[assembly: Json(typeof(List<Order>))]

Page<Order> page = Page<Order>.FromJson("""{"Items":[{"Id":7,"To":{"city":"Oslo"}}],"Next":2}""")!;
Console.WriteLine(page.Items[0].To!.City);
Console.WriteLine(page.ToJson());

Console.WriteLine(new Page<string> { Items = ["a", "b"] }.ToJson());

List<Order> orders = [new(8, null)];
Console.WriteLine(orders.ToJson());

[Json]
public partial record Order(int Id, Address? To);

public class Page<T>
{
    public List<T> Items { get; init; } = [];

    public int? Next { get; init; }
}

// Such as a class of another library.
public class Address
{
    public string? City { get; set; }
}
```

```text
Oslo
{"Items":[{"Id":7,"To":{"city":"Oslo"}}],"Next":2}
{"Items":["a","b"],"Next":null}
[{"Id":8,"To":null}]
```

What you can list:

- **A generic type with its arguments.** `Page<Order>` and `Page<string>` are two entries. Each
  gets code of its own, as direct as that of a type with `[Json]`.
- **A class or struct of another library**, or one of yours that isn't `partial`. Attributes on
  its members count. The settings of `[Json]` stand in the list.
- **A collection**, of the kinds [above](#collections-and-dictionaries): `List<Order>`,
  `Dictionary<string, Order>`, `List<int>`. For an array there is `Order.FromJsonArray`. As
  a member, a collection needs no entry.

What to know:

- It needs C# 14, which .NET 10 projects have.
- The methods are there in the project with the list, and nowhere else. Two projects can list
  the same type.
- Only what your project can access takes part: a private setter of another library stays
  unused.
- `where T : IJson<T>` doesn't take a listed type, because the type itself doesn't change. So
  `JsonAny.From`, `GetValue<T>` and your own generic methods take types with `[Json]` only.
  Give them one that has the listed type as a member. In
  [a converter](#your-own-formats), call `Page<Order>.ReadJson(ref reader)` and
  `page.WriteJson(ref writer)`.
- A class with [a list of derived types](#derived-types) can't be listed. It needs `[Json]`.

## Text that isn't English

Odinson writes every character outside ASCII as a `\u` code, as System.Text.Json does by default. A
Japanese, Arabic or Russian text gets two to three times as long that way, and nobody can read
it in a log. `UseRelaxedEscaping` writes the letters as they are:

```csharp
using Odinson;

Console.WriteLine(new Dish { Name = "寿司", Note = "très bon & < 10 €" }.ToJson());
Console.WriteLine(new PlainDish { Name = "寿司", Note = "très bon & < 10 €" }.ToJson());

[Json]
public partial class Dish
{
    public string Name { get; set; } = "";
    public string Note { get; set; } = "";
}

[Json(UseRelaxedEscaping = true)]
public partial class PlainDish
{
    public string Name { get; set; } = "";
    public string Note { get; set; } = "";
}
```

```text
{"Name":"\u5BFF\u53F8","Note":"tr\u00E8s bon \u0026 \u003C 10 \u20AC"}
{"Name":"寿司","Note":"très bon & < 10 €"}
```

> [!WARNING]
> Never put such JSON into an HTML page or a `<script>` element as it is. `<`, `>`, `&` and `'`
> are no longer escaped, so a text from a user could end the element and run as code. Use it
> where the JSON goes to a program: in an API that answers with `application/json`, a file, a
> queue or a log.
>
> This also counts for a type without the setting that has a member of such a type: that part
> isn't escaped. In System.Text.Json the encoder of the outer call decides for everything.

- It is what `JavaScriptEncoder.UnsafeRelaxedJsonEscaping` does in System.Text.Json, character for
  character. So emoji and all other characters above U+FFFF stay `\u` codes, and so do control
  characters, unusual spaces and characters that Unicode hasn't assigned.
- It counts for the strings, names, dictionary keys and enum names of the type itself. Types of
  its members decide for themselves. A `JsonAny` and what a converter writes are escaped as always.
- Reading doesn't change. Every reader of JSON understands both.
- A program that never uses it has none of its code.

## Objects that contain themselves

A child that knows its parent makes a cycle: the parent has the child, and the child has the
parent. JSON can't hold that, so writing such an object is a `JsonException` after 64 levels.
Mostly the link back says nothing that isn't in the JSON already. Leave it out:

```csharp
using System.Text.Json.Serialization;
using Odinson;

var root = new Folder { Name = "src" };
root.Folders.Add(new Folder { Name = "docs", Parent = root });
Console.WriteLine(root.ToJson());

[Json]
public partial class Folder
{
    public string Name { get; set; } = "";
    public List<Folder> Folders { get; set; } = [];

    [JsonIgnore]
    public Folder? Parent { get; set; }
}
```

```text
{"Name":"src","Folders":[{"Name":"docs","Folders":[]}]}
```

Where any object can lead back to any other, let Odinson find the cycles. With `IgnoreCycles`
an object is written as null inside itself:

```csharp
using System.Text.Json.Serialization;
using Odinson;

var ann = new Person { Name = "Ann" };
var bob = new Person { Name = "Bob", Friends = [ann] };
ann.Friends = [bob, new Person { Name = "Eve" }];
Console.WriteLine(ann.ToJson());

[Json(ReferenceHandler = JsonKnownReferenceHandler.IgnoreCycles)]
public partial class Person
{
    public string Name { get; set; } = "";
    public List<Person>? Friends { get; set; }
}
```

```text
{"Name":"Ann","Friends":[{"Name":"Bob","Friends":[null]},{"Name":"Eve","Friends":null}]}
```

- The same object twice side by side is no cycle. It is written twice.
- `[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]` leaves such a member out, as
  it leaves out any other null. So does `DefaultIgnoreCondition` on the type.
- The setting must be on all types of a document that can be part of a cycle. If one lacks it,
  the build says which.
- Finding cycles costs little. 121 departments that each know the one above them, 7.7 KB of
  JSON, take 5.1 µs on an Apple M1 as Native AOT. System.Text.Json takes 20.6 µs with the same
  option.
- Reading doesn't change. The null is read as null, so the link is gone.

Without `IgnoreCycles`, `WriteJson` to a stream may have sent a part of the document before it
comes to the error, and so may `WriteJsonAsync` if the document is larger than 1 MB.

## Derived types

List the types that a value may be of on their base class. JSON then says which one it is:

```csharp
using System.Text.Json.Serialization;
using Odinson;

Payment payment = Payment.FromJson("""{"Amount":9.5,"Last4":"4242","$type":"card"}""")!;
Console.WriteLine(payment);

payment = new Transfer(20, "NL01");
Console.WriteLine(payment.ToJson());

[Json]
[JsonDerivedType(typeof(Card), "card")]
[JsonDerivedType(typeof(Transfer), "transfer")]
public abstract partial record Payment(decimal Amount);

[Json]
public partial record Card(decimal Amount, string Last4) : Payment(Amount);

[Json]
public partial record Transfer(decimal Amount, string Iban) : Payment(Amount);
```

```text
Card { Amount = 9.5, Last4 = 4242 }
{"$type":"transfer","Iban":"NL01","Amount":20}
```

- `$type` may stand anywhere in the object. It is written first, and reading is fastest if it
  comes first.
- The derived types need `[Json]` too. They are only written with `$type` where the declared
  type is the one with the list: a `List<Payment>` has it, a `List<Card>` hasn't.
- A name can also be a number: `[JsonDerivedType(typeof(Card), 1)]`. Without a name the type
  is written, but never read.
- A name that isn't in the list is an error, and so is writing an object of a type that isn't.
- `[JsonPolymorphic]` changes that: `TypeDiscriminatorPropertyName` is another name for
  `$type`, `IgnoreUnrecognizedTypeDiscriminators` reads an unknown name as the base type, and
  `UnknownDerivedTypeHandling` writes an object that isn't listed as the base type or as the
  nearest one that is.

### Closed classes

Only types of its own project can derive from a `closed` class of C# 15, so there the compiler
knows the list. With .NET 11, `InferClosedTypePolymorphism` uses it:

```csharp
using System.Text.Json.Serialization;
using Odinson;

Shape shape = new Circle(2);
Console.WriteLine(shape.ToJson());
Console.WriteLine(Shape.FromJson("""{"$type":"Square","Side":3}"""));

[Json]
[JsonPolymorphic(InferClosedTypePolymorphism = true)]
public closed partial record Shape;

[Json]
public partial record Circle(double Radius) : Shape;

[Json]
public partial record Square(double Side) : Shape;
```

```text
{"$type":"Circle","Radius":2}
Square { Side = 3 }
```

- The name is that of the class, without its namespace. So renaming a class changes the JSON.
- A derived class without `[Json]` is a compiler error that says which one it is.
- If a derived class is closed too, those that derive from it are in the list in its place. What
  derives from a class that isn't closed is not in the list.
- With a `[JsonDerivedType]` on the class, only those attributes count, and a warning says so.

The list and its rules are those of System.Text.Json.

## Errors

Wrong JSON throws a `System.Text.Json.JsonException`. It says where the error is: the path to
the value, the line, and the byte in that line. Both count from zero.

```csharp
using System.Text.Json;
using Odinson;

const string Json = """
    {
      "Id": 7,
      "Lines": [ { "Sku": "a", "Quantity": 1 }, { "Sku": "b", "Quantity": "two" } ]
    }
    """;

try
{
    Order.FromJson(Json);
}
catch (JsonException error)
{
    Console.WriteLine(error.Message);
    Console.WriteLine($"{error.Path}, line {error.LineNumber}, byte {error.BytePositionInLine}");
}

[Json]
public partial record Order(int Id, List<Line> Lines);

[Json]
public partial record Line(string Sku, int Quantity);
```

```text
This is not a number of the expected kind. Path: $.Lines[1].Quantity | LineNumber: 2 | BytePositionInLine: 70.
$.Lines[1].Quantity, line 2, byte 70
```

The path and the message can contain names and `$type` values from the document, whole and with
their line breaks. If the JSON comes from someone you don't trust, treat them as input when you
write them to a log.

In a long array or in JSON lines, the values before the wrong one have already reached you,
and the position counts from the start of the stream.

### Without exceptions

An exception can take longer than reading the whole document. If wrong JSON is nothing unusual for
you, as with input from strangers, `TryFromJson` says so with its result:

```csharp
using Odinson;

ReadOnlySpan<byte> json = "{\"Sku\":\"a\",\"Quantity\":\"two\"}"u8;

if (Line.TryFromJson(json, out Line? line, out JsonError error, out int bytePosition))
    Console.WriteLine($"{line?.Quantity} of {line?.Sku}");
else
    Console.WriteLine($"{error} at byte {bytePosition}");

[Json]
public partial record Line(string Sku, int Quantity);
```

```text
InvalidNumber at byte 22
```

- It accepts what `FromJson` accepts. After an error the value is the default, and never one
  that was read in part.
- The document `null` is a class with the value null, so the result is true. For a struct it
  is an error.
- `bytePosition` counts from the first byte of the document. It isn't the column of a line.
- It takes a `string` too. The last argument is then the index of a character in it.
- There are shorter ones without the last two arguments.
- Streams, pipes, sequences and arrays of values have only the methods that throw.
- An exception of [your own converter](#your-own-formats) is `ConverterFailed` if it is a
  `JsonException`. Any other one reaches you, as it is a mistake in the program.
- It is an extension member, so the file needs `using Odinson;`, and the call needs C# 14, which
  is what .NET 10 has. With C# 13, write `JsonExtensions.TryFromJson(json, out Line? line)`.

[Every kind of error](reference.md#jsonerror)

### All exceptions

| When | Exception |
| --- | --- |
| Reading JSON that is wrong or doesn't fit the type | `JsonException` |
| Writing something nested more than 64 levels deep, such as [an object that contains itself](#objects-that-contain-themselves) | `JsonException` |
| Writing a `double` or `float` that is NaN or infinite | `ArgumentException`, as JSON has no such number |
| A stream or pipe fails, or you cancel | What the stream throws, `OperationCanceledException` |

What Odinson can't do with a type is an error when you build, not when the program runs:

```csharp
using Odinson;

[Json]
public partial class Message
{
    public object? Body { get; set; }
}
```

```text
error ODIN003: The type 'object?' of 'Message.Body' is not supported. Use JsonAny in place of 'object' for any JSON value, or a base type with [JsonDerivedType] if you know the types.
```

[Every message and what to do about it](reference.md#compiler-messages)

## Plug Odinson into a server

Servers, message queues and caches often have an interface of their own for what turns objects
into bytes. Every type with `[Json]` implements `IJson<T>`, so one generic class is enough for
all of them:

```csharp
using System.Buffers;
using System.Text;
using Odinson;

var server = new Server();
server.Use(typeof(Order), new OdinsonSerializer<Order>());
server.Use(typeof(Customer), new OdinsonSerializer<Customer>());
server.Receive(typeof(Order), """{"Id":7,"Total":12.50}"""u8);
server.Receive(typeof(Customer), """{"Name":"Ada"}"""u8);

[Json]
public partial record Order(int Id, decimal Total);

[Json]
public partial record Customer(string Name);

// Odinson for any interface like this one.
public sealed class OdinsonSerializer<T> : ISerializer
    where T : IJson<T>
{
    public object? Read(ReadOnlySpan<byte> json) => JsonExtensions.FromJson<T>(json);

    public void Write(object value, IBufferWriter<byte> output) => ((T)value).WriteJson(output);
}

// This stands for the server. It knows a type only when a message arrives.
public interface ISerializer
{
    object? Read(ReadOnlySpan<byte> json);
    void Write(object value, IBufferWriter<byte> output);
}

public sealed class Server
{
    private readonly Dictionary<Type, ISerializer> _serializers = [];

    public void Use(Type type, ISerializer serializer) => _serializers[type] = serializer;

    public void Receive(Type type, ReadOnlySpan<byte> json)
    {
        object value = _serializers[type].Read(json)!;
        var answer = new ArrayBufferWriter<byte>();
        _serializers[type].Write(value, answer);
        Console.WriteLine($"{value} -> {Encoding.UTF8.GetString(answer.WrittenSpan)}");
    }
}
```

```text
Order { Id = 7, Total = 12.50 } -> {"Id":7,"Total":12.50}
Customer { Name = Ada } -> {"Name":"Ada"}
```

**One registration per type.** A server that has only a `Type` while it runs can't get from there
to Odinson's code without reflection, and Odinson uses none. So name each type once when the
program starts, as above. In return it works with Native AOT, and a type that is missing shows
at once.

- `JsonExtensions` has `FromJson<T>`, `FromJsonAsync<T>` and `TryFromJson<T>` for generic code,
  and a value of type `T` has `WriteJson`, `WriteJsonAsync`, `TryWriteJson`, `ToJson` and
  `ToJsonUtf8Bytes`. They take what the generated methods take.
- A type that stands in [the list](#generic-types-and-types-of-other-libraries) doesn't implement
  `IJson<T>`. Call its methods in a class of your own.

### An interface of your own

The generated methods can implement an interface, also one with static members. Then the code
that uses it doesn't need to know Odinson:

```csharp
using System.Buffers;
using System.Text;
using Odinson;

Ping ping = Message.Parse<Ping>("""{"Number":9}""");
Message.Send(ping);

public interface IMessage
{
    void WriteJson(IBufferWriter<byte> output);
}

public interface IMessage<T> : IMessage
{
    static abstract T? FromJson(string json);
}

[Json]
public partial record Ping(int Number) : IMessage<Ping>;

public static class Message
{
    public static T Parse<T>(string json)
        where T : IMessage<T> => T.FromJson(json) ?? throw new ArgumentException("There is no message.", nameof(json));

    public static void Send(IMessage message)
    {
        var output = new ArrayBufferWriter<byte>();
        message.WriteJson(output);
        Console.WriteLine(Encoding.UTF8.GetString(output.WrittenSpan));
    }
}
```

```text
{"Number":9}
```

## ASP.NET Core

Read the request's body and write the response's body yourself. Both are pipes, so the bytes
go from the network into your object and back without a detour. This is from
[samples/WebApi](../samples/WebApi), which runs as it is:

<!-- samples/WebApi/Program.cs -->
```csharp
app.MapPost("/orders", async (HttpContext context) =>
{
    Order? order;
    try
    {
        order = await Order.FromJsonAsync(context.Request.BodyReader, context.RequestAborted);
    }
    catch (JsonException error)
    {
        return Results.BadRequest(error.Message);
    }

    if (order is null)
        return Results.BadRequest("The body is null.");
    orders[order.Id] = order;
    return Results.Created($"/orders/{order.Id}", null);
});

app.MapGet("/orders/{id:int}", async (int id, HttpContext context) =>
{
    if (!orders.TryGetValue(id, out Order? order))
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        return;
    }

    context.Response.ContentType = "application/json";
    await order.WriteJsonAsync(context.Response.BodyWriter, context.RequestAborted);
});
```

A handler that takes or returns an `Order` itself uses System.Text.Json, because ASP.NET Core does
that part. The next two sections change that. Each is a file to copy into your project.

### Minimal APIs: handlers with your types

ASP.NET Core lets a parameter read itself from the request, and a result write itself. This type
does both with Odinson, for every type with `[Json]`:

<!-- samples/WebApiBodies/Body.cs -->
```csharp
// The body of a request or a response, which Odinson reads and writes. A handler takes one or returns one.
public sealed record Body<T>(T Value) : IBindableFromHttpContext<Body<T>>, IResult
    where T : IJson<T>
{
    public static async ValueTask<Body<T>?> BindAsync(HttpContext context, ParameterInfo parameter)
    {
        if (!context.Request.HasJsonContentType())
            throw new BadHttpRequestException("The body is not declared as JSON.", StatusCodes.Status415UnsupportedMediaType);
        try
        {
            T? value = await JsonExtensions.FromJsonAsync<T>(context.Request.BodyReader, context.RequestAborted);
            return value is null ? throw new BadHttpRequestException("The body is null.") : new Body<T>(value);
        }
        catch (JsonException error)
        {
            throw new BadHttpRequestException(error.Message, error);
        }
    }

    public async Task ExecuteAsync(HttpContext context)
    {
        context.Response.ContentType = "application/json";
        await Value.WriteJsonAsync(context.Response.BodyWriter, context.RequestAborted);
    }
}
```

The handlers take one and return one. From [samples/WebApiBodies](../samples/WebApiBodies):

<!-- samples/WebApiBodies/Program.cs -->
```csharp
// What is wrong with a body is the answer.
app.Use(async (context, next) =>
{
    try
    {
        await next(context);
    }
    catch (BadHttpRequestException error)
    {
        await Results.Text(error.Message, statusCode: error.StatusCode).ExecuteAsync(context);
    }
});

app.MapPost("/orders", (Body<Order> body) =>
{
    Order order = body.Value;
    orders[order.Id] = order;
    return Results.Created($"/orders/{order.Id}", null);
});

app.MapGet("/orders/{id:int}", (int id) =>
    orders.TryGetValue(id, out Order? order) ? new Body<Order>(order) : Results.NotFound());
```

Wrong JSON, the document `null` and an empty body are answered with a 400 that says what is wrong,
a body that isn't declared as JSON with a 415, and one over the server's limit with a 413.

### Controllers

MVC asks its formatters who reads and writes a type. [OdinsonFormats.cs](../samples/Mvc/OdinsonFormats.cs)
in [samples/Mvc](../samples/Mvc) has one for each direction. Name each type once:

<!-- samples/Mvc/Program.cs -->
```csharp
builder.Services.AddControllers(static options => new OdinsonFormats().Add<Order>().AddTo(options.InputFormatters, options.OutputFormatters));
```

The controllers stay as they are:

<!-- samples/Mvc/Program.cs -->
```csharp
[ApiController]
[Route("orders")]
public sealed class OrdersController : ControllerBase
{
    private static readonly ConcurrentDictionary<int, Order> s_orders = new();

    [HttpPost]
    public IActionResult Create(Order order)
    {
        s_orders[order.Id] = order;
        return Created($"/orders/{order.Id}", null);
    }

    [HttpGet("{id:int}")]
    public ActionResult<Order> Get(int id) => s_orders.TryGetValue(id, out Order? order) ? order : NotFound();
}
```

- Types that you don't add, such as a `List<Order>` that an action returns, stay with
  System.Text.Json.
- A wrong body gives the usual answer with a 400, and Odinson's message is in it.
- An action that returns `null` gives the usual 204 without a body.

## HttpClient

Read from the response's stream, and send the bytes. This is from
[samples/HttpClient](../samples/HttpClient):

<!-- samples/HttpClient/Program.cs -->
```csharp
using var content = new ByteArrayContent(new Order(7, "Ada", 12.5m).ToJsonUtf8Bytes());
content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
using HttpResponseMessage created = await http.PostAsync("orders", content);
created.EnsureSuccessStatusCode();

await using Stream stream = await http.GetStreamAsync("orders/7");
Order? order = await Order.FromJsonAsync(stream);
```

For a long array, `FromJsonArrayAsync(stream)` gives you the first elements while the rest is
still on its way.

## Native AOT and trimming

There is nothing to set up: no context class, no attribute for the trimmer, no warnings.
Odinson uses no reflection, and a method that you don't call isn't in your program.
[samples/NativeAot](../samples/NativeAot) is a project with `PublishAot`:

```
dotnet publish -c Release
```

It works the same for WebAssembly. [samples/WebAssembly](../samples/WebAssembly) builds with
[NetWasm](https://github.com/zion-sati/NetWasm).

On x64, Native AOT compiles for processors without AVX2 unless you say otherwise, so that the
program starts on old ones too. If yours only has to run on processors from about 2013 on,
this lets Odinson and .NET itself use AVX2:

```
dotnet publish -c Release -p:IlcInstructionSet=x86-64-v3
```

If you only publish for x64, it can go into the project file as
`<IlcInstructionSet>x86-64-v3</IlcInstructionSet>`. Such a program doesn't start on a processor
without them. ARM64 needs no setting, and without Native AOT, .NET uses what the processor has.
