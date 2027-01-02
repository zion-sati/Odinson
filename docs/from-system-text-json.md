# Moving from System.Text.Json

You can move one type at a time. Both libraries read and write the same JSON, use the same
attributes and throw the same `JsonException`, so an `Order` written by one is read by the
other.

## Steps

1. Add `[Json]` and `partial` to the type, and to the types of its members. Put those that can't
   have it, such as generic ones, [in a list](usage.md#generic-types-and-types-of-other-libraries).
2. Build. A message says so if a type uses something that Odinson can't do yet, and
   [the list](reference.md#compiler-messages) says what to do about it.
3. Replace the calls, as in the table below.
4. Remove the type from your `JsonSerializerContext`. Remove the context when it is empty.

```csharp
using System.Text.Json;
using Odinson;

var order = new Order(7, "Zoë");
string theirs = JsonSerializer.Serialize(order);
string ours = order.ToJson();
Console.WriteLine(ours);
Console.WriteLine(theirs == ours);
Console.WriteLine(Order.FromJson(theirs) == JsonSerializer.Deserialize<Order>(ours));

[Json]
public partial record Order(int Id, string Customer);
```

```text
{"Id":7,"Customer":"Zo\u00EB"}
True
True
```

## What to replace by what

| System.Text.Json | Odinson |
| --- | --- |
| `JsonSerializer.Deserialize<Order>(json)` for text, bytes or a stream | `Order.FromJson(json)` |
| `JsonSerializer.DeserializeAsync<Order>(stream)` | `Order.FromJsonAsync(stream)` |
| `JsonSerializer.DeserializeAsyncEnumerable<Order>(stream)` | `Order.FromJsonArrayAsync(stream)` |
| The same with `topLevelValues: true` | `Order.FromJsonLinesAsync(stream)` |
| `JsonSerializer.Deserialize<Order[]>(bytes)` | `Order.FromJsonArray(bytes)` |
| `JsonSerializer.Serialize(order)` | `order.ToJson()` |
| `JsonSerializer.SerializeToUtf8Bytes(order)` | `order.ToJsonUtf8Bytes()` |
| `JsonSerializer.Serialize(stream, order)` | `order.WriteJson(stream)` |
| `JsonSerializer.SerializeAsync(stream, order)` | `order.WriteJsonAsync(stream)` |
| `JsonSerializer.SerializeAsync(stream, orders)` for a list or an `IAsyncEnumerable` | `Order.WriteJsonArrayAsync(stream, orders)`, with `orders.ToAsyncEnumerable()` for a list |
| `JsonSerializer.Serialize(utf8JsonWriter, order)` | `order.WriteJson(buffer)`, with the buffer that the writer had |
| `JsonSerializerContext` and `[JsonSerializable(typeof(Order))]` | `[Json]` on the type |
| `[JsonSerializable(typeof(Page<Order>))]`, for a generic type, a list or a type of another library | [`[assembly: Json(typeof(Page<Order>))]`](usage.md#generic-types-and-types-of-other-libraries), then `Page<Order>.FromJson(json)` and `page.ToJson()` |
| `[JsonSourceGenerationOptions]` on the context | The same settings in each `[Json]`, as in the next table |
| `class XConverter : JsonConverter<X>` | [A class with two static methods](usage.md#your-own-formats) |
| `JsonElement`, `JsonDocument` | [`JsonAny`](usage.md#json-you-dont-know). There is nothing to dispose |
| `JsonNode`, to change a document | A `[Json]` type with `[JsonExtensionData]` |

| Option | Odinson |
| --- | --- |
| `PropertyNamingPolicy` | `[Json(PropertyNamingPolicy = …)]` on the type |
| `UseStringEnumConverter`, or a `JsonStringEnumConverter` in `Converters` | `[Json(UseStringEnumConverter = true)]` on the type |
| `DefaultIgnoreCondition` | `[Json(DefaultIgnoreCondition = …)]` on [each type](usage.md#for-all-members-of-a-type) that it is for. The option covers all types at once |
| `UnmappedMemberHandling` | `[JsonUnmappedMemberHandling]` on the type |
| `IncludeFields` | `[JsonInclude]` on the fields |
| `NumberHandling` | [`[JsonNumberHandling]`](usage.md#numbers-in-strings) on the type or the member |
| `AllowTrailingCommas`, `ReadCommentHandling` | Not there. [Clean the text first](#comments-and-indented-json), such as that of a settings file |
| `WriteIndented` | Not there. [Indent the finished JSON](#comments-and-indented-json) where a person reads it |
| `Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping` | [`[Json(UseRelaxedEscaping = true)]`](usage.md#text-that-isnt-english) on each type that it is for. The output is the same. Other encoders aren't there |
| `PropertyNameCaseInsensitive` | [`[Json(PropertyNameCaseInsensitive = true)]`](usage.md#names-in-any-case) on each type that it is for. It finds the same names |
| `ReferenceHandler.IgnoreCycles` | `[Json(ReferenceHandler = JsonKnownReferenceHandler.IgnoreCycles)]` on [the types that can be part of a cycle](usage.md#objects-that-contain-themselves) |
| `ReferenceHandler.Preserve` | Not there, and an error when you build. Stay with System.Text.Json for documents with `$id` and `$ref` |
| `JsonSerializerDefaults.Web`, which ASP.NET Core uses | `CamelCase` naming, [`PropertyNameCaseInsensitive`](usage.md#names-in-any-case), and [`[JsonNumberHandling]`](usage.md#numbers-in-strings) to read a number in a string |

## What is different

- **The types of members aren't found on their own.** Each class or struct needs `[Json]`, or a
  place [in the list](usage.md#generic-types-and-types-of-other-libraries). The compiler says which
  are missing.
- **A type is read and written as it is declared.** For a member of type `object` there are
  [four ways](#members-of-type-object). A generic method needs `where T : IJson<T>`, which
  every type with `[Json]` fulfills, and a listed one doesn't: `JsonAny.From(value).ToJson()` writes any such `T`, and
  `JsonAny.FromJson(json).GetValue<T>()` reads it. Types known only at run time stay with
  System.Text.Json.
- **A collection of your own**, such as a class that derives from `List<int>`, can't have
  `[Json]`. Make the member a `List<int>`, or give it a converter.
- **A document of up to 1 MB is in memory as a whole** when `FromJsonAsync` reads it or
  `WriteJsonAsync` writes it. System.Text.Json begins with 16 KB. Above that, both work in pieces,
  but Odinson only with collections, and [some documents](usage.md#async) are held as a whole.
- **An object that contains itself** is a `JsonException` in both libraries, after 64 levels.
  With a `JsonSerializerContext`, System.Text.Json can throw an `InvalidOperationException`
  instead. With `IgnoreCycles` both write the same nulls, and Odinson also finds a cycle that
  goes through a converter.
- **JSON lines need white space between values.** `1 2` is two values, `nullnull` is an error.
- **A collection without a setter** isn't filled by either library. Odinson says so when you
  build.
- **An enum with two names for one value**, from a library: when you build, only the alphabetical
  order of the names is known, so `HttpStatusCode` 300 is written as `Ambiguous` and not as
  `MultipleChoices`. Both are read. In your own enums the first one counts, in both libraries.
  Where the name matters, give the member a converter.
- **Enum converters with settings**, such as a naming policy: use `[JsonStringEnumMemberName]`.
- **`$type` may stand anywhere**, as with `AllowOutOfOrderMetadataProperties`. Other names that
  begin with `$` are ordinary unknown members, not errors. Interfaces can't have a list of
  derived types: use an abstract class.
- **A date with a point but no digits after it**, such as `2024-01-01T00:00:00.Z` or
  `2024-01-01T00:00:00.+01:00`, is an error. System.Text.Json accepts it.
- **The hour 24 in a date**, as in `2024-01-01T24:00:00`, and **a plus sign before a `Version`**,
  as in `+1.2`, are errors. System.Text.Json accepts them since .NET 11.
- **Messages of exceptions** have other words. Path, line and position are the same.
  Only for a name that isn't valid text the position can differ, by the white space before it.

## Members of type object

System.Text.Json's source generator compiles a member of type `object`, but not every use of
it works. Writing throws a `NotSupportedException` unless the value's own type is listed with
`[JsonSerializable]`, even for an `int` or a `string`. Reading always gives a `JsonElement`.

Odinson says so when you build: [ODIN003](reference.md#compiler-messages). Choose one of these
instead.

### Any JSON: JsonAny

`JsonAny.From` takes text, a `bool`, a number or a value of a type with `[Json]`:

```csharp
using System.Text.Json;
using Odinson;

Setting[] settings = [new("retries", JsonAny.From(3)), new("mode", JsonAny.From("fast")), new("size", JsonAny.From(new Size(4, 2)))];
foreach (Setting setting in settings)
{
    string json = setting.ToJson();
    Setting read = Setting.FromJson(json)!;
    string value = read.Value.Kind switch
    {
        JsonValueKind.Number => $"the number {read.Value.GetInt32()}",
        JsonValueKind.Object => $"{read.Value.GetValue<Size>()}",
        _ => $"the text {read.Value}",
    };
    Console.WriteLine($"{json} has {value}");
}

[Json]
public partial record Setting(string Name, JsonAny Value);

[Json]
public partial record Size(int Width, int Height);
```

```text
{"Name":"retries","Value":3} has the number 3
{"Name":"mode","Value":"fast"} has the text fast
{"Name":"size","Value":{"Width":4,"Height":2}} has Size { Width = 4, Height = 2 }
```

The JSON is the same as with an `object` member. A `JsonAny` that was never set can't be
written, so make the member a `JsonAny?` if it may be missing.

### A few types that you know: a base class

```csharp
using System.Text.Json.Serialization;
using Odinson;

var drawing = new Drawing("plan", new Circle(2));
Console.WriteLine(drawing.ToJson());
Console.WriteLine(Drawing.FromJson(drawing.ToJson())!.Shape);

[Json]
public partial record Drawing(string Name, Shape Shape);

[Json]
[JsonDerivedType(typeof(Circle), "circle")]
[JsonDerivedType(typeof(Square), "square")]
public abstract partial record Shape;

[Json]
public partial record Circle(double Radius) : Shape;

[Json]
public partial record Square(double Side) : Shape;
```

```text
{"Name":"plan","Shape":{"$type":"circle","Radius":2}}
Circle { Radius = 2 }
```

The JSON differs: an `object` member has no `$type`. It is what System.Text.Json writes with
the same attributes. `[JsonDerivedType(typeof(Circle))]`, without a name, leaves `$type` out,
but then nothing can tell which type to read. See [Derived types](usage.md#derived-types).

With C# 15 and .NET 11, a `closed` class needs no list:
`[JsonPolymorphic(InferClosedTypePolymorphism = true)]` works as in System.Text.Json. See
[Closed classes](usage.md#closed-classes).

### The type depends on another member: read it in two steps

An event often comes as its name and a payload. Keep the payload as `JsonAny`, look at the
name, and read the payload into the right type:

```csharp
using Odinson;

Envelope[] stored = [new("ItemReceived", JsonAny.From(new ItemReceived(10))), new("ItemDispatched", JsonAny.From(new ItemDispatched(4, "Oslo")))];
int stock = 0;
foreach (Envelope envelope in stored)
{
    string json = envelope.ToJson();
    Console.WriteLine(json);
    Envelope read = Envelope.FromJson(json)!;
    stock += read.Name switch
    {
        "ItemReceived" => read.Payload.GetValue<ItemReceived>()!.Quantity,
        "ItemDispatched" => -read.Payload.GetValue<ItemDispatched>()!.Quantity,
        _ => throw new InvalidOperationException($"'{read.Name}' is not an event."),
    };
}

Console.WriteLine(stock);

[Json]
public partial record Envelope(string Name, JsonAny Payload);

[Json]
public partial record ItemReceived(int Quantity);

[Json]
public partial record ItemDispatched(int Quantity, string To);
```

```text
{"Name":"ItemReceived","Payload":{"Quantity":10}}
{"Name":"ItemDispatched","Payload":{"Quantity":4,"To":"Oslo"}}
6
```

The JSON is the same as with an `object` member. The two members may stand in any order.

### It must stay an object: a converter

The converter decides which types there are, and what each kind of JSON becomes:

```csharp
using System.Text.Json;
using System.Text.Json.Serialization;
using Odinson;

foreach (object value in (object[])["warm", true, 21, 21.5m])
{
    string json = new Reading("hall", value).ToJson();
    object read = Reading.FromJson(json)!.Value!;
    Console.WriteLine($"{json} has a {read.GetType().Name}");
}

[Json]
public partial record Reading(string Room, [property: JsonConverter(typeof(PlainValueConverter))] object? Value);

public static class PlainValueConverter
{
    public static object? Read(ref JsonReader reader) => reader.PeekValueKind() switch
    {
        JsonValueKind.String => reader.GetString(),
        JsonValueKind.True or JsonValueKind.False => reader.GetBoolean(),
        _ => reader.GetDecimal(),
    };

    public static void Write(ref JsonWriter writer, object value)
    {
        switch (value)
        {
            case string text: writer.WriteString(text); break;
            case bool flag: writer.WriteBoolean(flag); break;
            case int number: writer.WriteNumber(number); break;
            case decimal number: writer.WriteNumber(number); break;
            default: throw new NotSupportedException($"A value of type {value.GetType()} can't be written.");
        }
    }
}
```

```text
{"Room":"hall","Value":"warm"} has a String
{"Room":"hall","Value":true} has a Boolean
{"Room":"hall","Value":21} has a Decimal
{"Room":"hall","Value":21.5} has a Decimal
```

The JSON is the same as with an `object` member. What is read isn't: here every number is a
`decimal`, where System.Text.Json gives a `JsonElement`. `writer.WriteValue(value)` writes a
value of a type with `[Json]`.

## Comments and indented JSON

System.Text.Json's `JsonNode` does both, also with Native AOT:

```csharp
using System.Text.Json;
using System.Text.Json.Nodes;
using Odinson;

const string Text = """
    {
      // Seconds.
      "Timeout": 30,
    }
    """;
var relaxed = new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
Options options = Options.FromJson(JsonNode.Parse(Text, null, relaxed)!.ToJsonString())!;
Console.WriteLine(options.Timeout);
Console.WriteLine(JsonNode.Parse(options.ToJson()));

[Json]
public partial record Options(int Timeout);
```

```text
30
{
  "Timeout": 30
}
```
