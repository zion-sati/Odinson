# Odinson: design

This page says what Odinson does and why. The rule for everything not listed here:
**Odinson does what System.Text.Json does with its default options.**

## Parts and targets

| Part | Target | Job |
| --- | --- | --- |
| `Odinson` | net10.0 and net11.0 | The attribute, `JsonReader`, `JsonWriter`, `JsonAny`, streams |
| Generator, in the same package | netstandard2.0 | Writes one reader and one writer for each `[Json]` type and each listed one |

`System.Text.Json` is part of every target. Odinson uses its attributes and its
`JsonException`, so your `catch` blocks keep working, and nothing else. The package has
no dependencies.

There is one form of generated code: plain C# that reads and writes your members in
order, without tables, delegates or reflection. Reading is fastest where a document has
the members in that order and no spaces, as one that Odinson or System.Text.Json wrote
does: the next name is then compared as it stands. Any other order works too. Every type
inside a `[Json]` type is a built-in type, a collection of supported types, a `[Json]`
type itself, one in the list, or has a converter. Anything else is a compile error that names the member.
The generator never skips a member it can't handle without telling you.

## The attribute

`System.Text.Json.Serialization` has a public class `JsonAttribute` too. So that
`[Json]` means Odinson in a file that imports both, the package adds one global alias:
`global using JsonAttribute = Odinson.JsonAttribute;`. It doesn't need
`ImplicitUsings`. One case remains: when both `using` lines stand *inside* a
namespace, C# looks at them before the alias and reports `CS0104`. Move them above the
namespace, or write `[Odinson.Json]`.

`[assembly: Json(typeof(Page<Order>))]` lists a type that can't be marked. Its methods are
C# 14 extension members in a class of their own, with the same code inside. The class is
`internal` and has the compiler's `[Embedded]` attribute, so that no other project sees it,
not even one with `InternalsVisibleTo`. Two projects can then list the same type without
making calls ambiguous. Nothing is registered and nothing is looked up at run time: a type
that another one has as a member is called directly, listed or marked.

## API

Generated on `Order`:

| Read | |
| --- | --- |
| `Order? FromJson(ReadOnlySpan<byte>)` | UTF-8. Also takes a `byte[]` and `"..."u8` |
| `Order? FromJson(ReadOnlyMemory<byte>)` | The same |
| `Order? FromJson(in ReadOnlySequence<byte>)` | One segment is read in place, several are first copied to a pooled buffer |
| `Order? FromJson(string)` | Converted to UTF-8 in a pooled buffer |
| `Order? FromJson(Stream)` | Synchronous reads |
| `ValueTask<Order?> FromJsonAsync(Stream, CancellationToken)` | |
| `ValueTask<Order?> FromJsonAsync(PipeReader, CancellationToken)` | |
| `Order?[]? FromJsonArray(ReadOnlySpan<byte>)` | A whole array |
| `IAsyncEnumerable<Order?> FromJsonArrayAsync(Stream, CancellationToken)` | An array, one element at a time. The document `null` has no elements |
| `IAsyncEnumerable<Order?> FromJsonLinesAsync(Stream, CancellationToken)` | JSON lines, one value at a time. Any white space may stand between them |

| Write | |
| --- | --- |
| `void WriteJson(IBufferWriter<byte>)` | |
| `void WriteJson(Stream)` | Synchronous writes |
| `bool TryWriteJson(Span<byte>, out int bytesWritten)` | Your buffer: allocates nothing, never writes past the end, `false` means too small |
| `ValueTask WriteJsonAsync(Stream, CancellationToken)` | |
| `ValueTask WriteJsonAsync(PipeWriter, CancellationToken)` | |
| `string ToJson()`, `byte[] ToJsonUtf8Bytes()` | |
| `static ValueTask WriteJsonArrayAsync(Stream, IAsyncEnumerable<Order?>, CancellationToken)` | Sent and flushed whenever the next element is not there yet |
| `static ValueTask WriteJsonLinesAsync(Stream, IAsyncEnumerable<Order?>, CancellationToken)` | The same |

For a class, `FromJson` returns `Order?`: the document `null` is null, as in
System.Text.Json. For a struct it returns `Order`, and `null` is an error.

The span overload has priority, so that an array fits only one of the overloads. That
needs C# 13 in your project; .NET 10 projects have C# 14.

Two more methods are what generated code and converters call for a nested value:
`static Order ReadJson(ref JsonReader)` and `void WriteJson(ref JsonWriter)`. Every
method in the tables is one line that ends in them. A trimmed program contains only
the ones it calls.

## Reading: what happens when

"Same" means the same as System.Text.Json's defaults.

| Input | Result | |
| --- | --- | --- |
| Member twice | The last one wins, also in dictionaries | Same |
| Member missing | The property keeps its value; a constructor parameter gets its default | Same |
| `required` or `[JsonRequired]` member missing | Error that names the members | Same |
| Unknown member | Skipped | Same |
| Names | Compared exactly, upper and lower case differ. `PropertyNameCaseInsensitive` ignores that | Same |
| `null` for a value type | Error | Same |
| `null` for a reference type | `null`, also where the annotation says non-nullable | Same |
| `null` as the whole document | `null` for a class, an error for a struct | Same |
| Integer out of range, `1.0` or `1e2` for an integer | Error | Same |
| `1e999` for a `double` | Infinity | Same |
| Number in a string | Error, unless `[JsonNumberHandling]` allows it | Same |
| Enum | Number, or name with `JsonStringEnumConverter` or `UseStringEnumConverter` | Same |
| Deeper than 64 levels, in skipped values too | Error | Same |
| Data after the value, comments, trailing commas | Error | Same |
| Byte order mark | Error in a span, skipped in a stream | Same |
| Escapes in names and strings | Decoded; a lone surrogate is an error | Same |
| Invalid UTF-8 | Error in a string that is read; accepted where it is skipped | Same |
| List without a setter | Not filled, and the generator says so when you build | Same, but not silent |

The object is created after all its members were read, with one `new` expression for
constructor parameters and `required` members. An `init` member that isn't in the
document keeps the default that the type gives it. The constructor is chosen as
System.Text.Json chooses it.

An array or a list first goes into a buffer of 16 elements on the stack. Most end in it, and
then get exactly the memory they need. Structs of more than 64 bytes are left out of this,
because lists can be inside each other.

## Writing

The output is byte for byte what System.Text.Json writes by default: declared members
first and then those of the base class, enums as numbers unless an attribute says otherwise, and everything outside ASCII
plus `<`, `>`, `&`, `'`, `+` and `` ` `` escaped. NaN and infinity are errors, and so
is a depth over 64, which is also how a cycle ends unless the type has `IgnoreCycles`. After an error, an
`IBufferWriter<byte>` or a stream may already hold a part of the document.

A document that becomes an array, such as from `ToJsonUtf8Bytes`, is written into pooled buffers. When one
is full, another comes after it, so a large document is copied only once, at the end.

## Attributes

These work: `JsonPropertyName`, `JsonIgnore` with its conditions, `JsonInclude`,
`JsonRequired`, `JsonConstructor`, `JsonPropertyOrder`, `JsonNumberHandling`,
`JsonUnmappedMemberHandling`, `JsonExtensionData` with `JsonAny`,
`JsonStringEnumMemberName`, `JsonPolymorphic` and `JsonDerivedType`, and `JsonConverter`
for a static converter or `JsonStringEnumConverter`. Any other System.Text.Json attribute on a `[Json]` type is a compile error, never ignored.

`JsonStringEnumConverter` stands for Odinson's own code: the generator puts the names,
where each one ends, and the values into the program as constant data. Reading compares
the name with those of the same length. For an enum with eight names or more, the generator also
works out a place for each one, so the reader goes straight to it, and the time
doesn't grow with the enum. Writing does the same with the values, unless they go up one by one:
then the value itself says where its name is. Only what isn't found goes the long way:
another case, white space, several names, a number. The spelling with escapes is worked
out while building too.

`JsonAny` is a struct around the value's own bytes. There is no table of what is inside,
so reading one costs a check of its form and one copy, and a program that never uses it has
none of its code. Wrong text in a string is found when the string is used, as in
System.Text.Json. It is written like every other value, so white space goes and the same
characters are escaped.

A type with a list of derived types first looks for the member that says the type, on a copy
of the reader. If it comes first, as it does in what Odinson and System.Text.Json write,
that is one comparison. Then the listed type's own method reads the object from its start.
The generator knows the whole list, so there is no table and no lookup by `Type`. A type
that has no list and is in none has the same code as before.

For a closed class the generator finds the derived types itself. It keeps an index of the
project's classes that have a base, made from the syntax alone, and looks up those that name the
closed class. An edit that adds or removes none leaves the index as it is. From there on the
list is like one from attributes, so the generated code is the same.

Naming is a setting of the type:
`[Json(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]`. The names are made when you build,
so it costs nothing at run time. `UseStringEnumConverter = true` is the second one. As the
option of that name in System.Text.Json, it comes before a converter on the enum and after
one on the member.

`PropertyNameCaseInsensitive = true` is the third. Names are then
compared eight bytes at a time: the two cases of an ASCII letter differ in one bit, which may differ
where the name has a letter and nowhere else. So the next member is still found where it is expected,
in one step. Names with other letters are compared as .NET's `OrdinalIgnoreCase` does, as in
System.Text.Json. A type without the setting has the same code as before.

`UseRelaxedEscaping = true` is the fourth. The strings of such a type go through a method of their
own, so nothing changes for other types, and a program without one has none of its code. The
rule is System.Text.Json's `UnsafeRelaxedJsonEscaping`, one bit for each character. Alike pages of
256 characters are there once, so the table takes 1.8 KB. The text is turned into UTF-8 16
characters at a time, in any mix of those that take one, two and three bytes. Another table of
1.4 KB says how to put their bytes together. Names are written with the same rule when you build.

`ReferenceHandler = JsonKnownReferenceHandler.IgnoreCycles` is the fifth. The generated code
then tells the writer which objects and collections are open, and the writer keeps one place
for each level, so nothing is looked up in a table. A type without the setting has the same
code as before. The generator walks the types that a type contains: where a cycle is possible,
all must have the setting, because else the result would depend on where the cycle begins.

## Errors

In generated code, the reader and writer work on spans, allocate nothing and never throw.
The first error is kept as a state with its position, and every later call returns at once.
`TryFromJson` returns that state. The other entry methods throw one `JsonException` with line,
position and path. The path is found by scanning the document again up to the error, so
reading pays nothing for it.

A converter must not see made-up values after an error. The methods it calls, such as
`reader.GetDecimal()`, therefore throw at once. `TryFromJson` catches what they throw.

## Converters

A converter is a type with two static methods. `[JsonConverter]` names it, on a member or
on the type of the value; the member's own comes first.

```csharp
[JsonConverter(typeof(CelsiusConverter))]
public readonly record struct Celsius(double Degrees);

public static class CelsiusConverter
{
    public static Celsius Read(ref JsonReader reader) => new(reader.GetDouble());

    public static void Write(ref JsonWriter writer, Celsius value) => writer.WriteNumber(value.Degrees);
}
```

The generated code calls them directly, so there is no object to create, no boxing and
no virtual call. A converter for System.Text.Json has instance methods and other types for
its reader and writer. Odinson can't call it, and says so when you build. One class can
hold both kinds, because the methods don't get in each other's way.

| | |
| --- | --- |
| The value's type | Exactly the type of the member. A converter for `T` also serves `T?` if `T` is a value type |
| `null` | Handled before the converter for a class and for `T?`. A converter for a struct sees it, as in System.Text.Json |
| Elements | A converter on a type also works in lists, dictionaries and other `[Json]` types |
| Objects | `for (bool more = reader.EnterObject(); more; more = reader.NextProperty())`, with `GetPropertyName()` and then the value |
| Arrays | The same with `EnterArray()` and `NextItem()` |
| Nested `[Json]` types | `reader.GetValue<T>()` and `writer.WriteValue(value)` |
| What it must do | Read exactly one value and write exactly one. Anything else is an error, so a wrong converter can't damage the document around it |
| Its own errors | `throw new JsonException("…")`. Odinson adds line, position and path. Exceptions of other types pass through |

The writer puts the commas. If writing fails, for example because a buffer is full, the
writer's methods do nothing from then on and the call ends with the error. Only a value
nested too deep throws at once, because a converter that follows a cycle would never end.

A `[Json]` type can't have a converter itself: it has generated code already.

## Async

Only waiting for bytes is asynchronous. Parsing is not.

- **One value:** `FromJsonAsync` fills a buffer to the end and parses once, as long as the
  document is no larger than 1 MB.
- **A larger one is read in pieces.** What makes an object large are its lists, dictionaries and
  other collections. A scanner looks for the last comma between two elements of the one that is
  open. What is before it gets brackets and is read as a small document by the same generated
  methods, and the rest goes to the front of the buffer. Each byte is scanned once.
- **All the rest is an outline:** the document's text with an empty collection in the place of each
  large one. It is read at the end, by the reader of any other document. Where that finds an empty
  collection, it asks whether a large one belongs there. So a type needs no second reader, only a
  few lines that say which of its members are collections, and only programs that read from
  a stream contain them. A long string that is a member goes into the outline as it comes, so it
  needs as much memory as in one piece. Errors have the same message, path, line and position as in
  one piece, and the first one counts.
- **Many values:** `FromJsonArrayAsync` holds one element at a time. A small scanner
  looks only for the element's end. It remembers where it stopped, so each byte is
  scanned once however small the pieces are. Then the element is parsed once. Trying
  to parse a cut-off element again and again would be quadratic for small pieces and
  would run your constructors more than once.
- **Writing** goes synchronously into a buffer, which is sent at the end. If that reaches 1 MB, it
  is thrown away and the document is written once more, without its collections. Then these follow,
  some elements at a time, and the next ones only after the last 240 KB are sent. So small
  documents pay nothing for it, and a large one pays for 1 MB more. What perhaps can't be read from
  twice, such as an `IEnumerable<T>` that is no collection, first says so, and then the document is
  written as a whole.
- Many values are sent about 16 KB at a time. If the next one isn't there yet, everything written so
  far goes out first, so nobody waits for a value that exists.
- An error in one of many values says where it stands in the whole stream: line, column
  and, in an array, the element's number in the path.
- Words that touch, such as `nullnull`, are an error in JSON lines. System.Text.Json
  reads them as two values.
- A read or write that completes at once doesn't allocate. Pooled buffers are returned
  on every way out, cancellation included, and cleared before that, because a document
  can hold a password. Nothing blocks on a task.

The few asynchronous methods live in the library, not in generated code. The build for
net11.0 compiles them with runtime async: the runtime itself suspends and resumes them,
without a state machine from the compiler. Nothing else differs between the two builds.

## Size

A feature that a type doesn't ask for adds no code. The library's parts are separate
static methods, so a program without `decimal` has no decimal parser.

## Versions

Odinson follows [semantic versioning](https://semver.org). Within a major version:

- A program or library that was built with an older version runs with a newer one, without
  building it again. That includes the generated code inside it, so the library's members
  for generated code, which editors hide, stay too. A test compares all of them with
  [a list](../tests/Odinson.Tests/Compatibility/PublicApi.txt).
- The same input is accepted, and the same JSON is written. A fix for something that differs
  from this page or from System.Text.Json's defaults is not a breaking change.
- The words of exception messages can change in any version. The exception's type, `Path`,
  `LineNumber` and `BytePositionInLine` don't.
- Generated code can change in any version. New errors and warnings of the compiler are only
  for code that didn't work.
