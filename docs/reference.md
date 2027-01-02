# API and compiler messages

[How to use Odinson](usage.md) shows most of this at work.

## The attribute

| | |
| --- | --- |
| `[Json]` | On a `partial` class, record, struct or record struct: adds the methods below |
| `[assembly: Json(typeof(Page<Order>))]` | Adds them to a type that can't have `[Json]`. See [Generic types and types of other libraries](usage.md#generic-types-and-types-of-other-libraries). It takes the same settings |
| `[Json(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]` | Changes the names of all members. Also `SnakeCaseLower`, `SnakeCaseUpper`, `KebabCaseLower`, `KebabCaseUpper` |
| `[Json(PropertyNameCaseInsensitive = true)]` | Finds names whatever their case, as the option of System.Text.Json does. See [Names in any case](usage.md#names-in-any-case) |
| `[Json(DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]` | Leaves out null members of this type. Also `WhenWritingDefault`. See [For all members of a type](usage.md#for-all-members-of-a-type) |
| `[Json(UseStringEnumConverter = true)]` | Writes the enums in its members by name. See [Enums by name](usage.md#enums-by-name) |
| `[Json(UseRelaxedEscaping = true)]` | Writes the letters of all languages as they are, not as `\u` codes. Not for HTML. See [Text that isn't English](usage.md#text-that-isnt-english) |
| `[Json(ReferenceHandler = JsonKnownReferenceHandler.IgnoreCycles)]` | Writes null for an object inside itself. See [Objects that contain themselves](usage.md#objects-that-contain-themselves) |

`System.Text.Json.Serialization` has a class `JsonAttribute` too. The package makes `[Json]`
mean Odinson's, also in a file that imports both. If C# still reports `CS0104`, both `using`
lines stand inside a namespace: move them above it, or write `[Odinson.Json]`.

Attributes of `System.Text.Json.Serialization` that work:

| | On | |
| --- | --- | --- |
| `[JsonPropertyName("name")]` | Property, field | Its name in JSON |
| `[JsonPropertyOrder(1)]` | Property, field | Written in ascending order. Without it, 0 |
| `[JsonIgnore]`, with or without `Condition` | Property, field | Left out always, or on a condition |
| `[JsonIgnore(Condition = ...)]` | Type, from .NET 11 on | The condition for its members that have none of their own |
| `[JsonInclude]` | Property, field | Takes part although it isn't public, or although it is a field |
| `[JsonRequired]` | Property, field | An error if the document lacks it, like C#'s `required` |
| `[JsonConstructor]` | Constructor | The one to call |
| `[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]` | Type | A member that the type doesn't have is an error |
| `[JsonConverter(typeof(MyConverter))]` | Type, property, field | [Your own format](usage.md#your-own-formats), with two static methods |
| `[JsonConverter(typeof(JsonStringEnumConverter<T>))]` | Enum, property, field | [Enums by name](usage.md#enums-by-name) |
| `[JsonStringEnumMemberName("name")]` | Name of an enum | Its name in JSON |
| `[JsonNumberHandling(...)]` | Type, property, field | [Numbers in strings](usage.md#numbers-in-strings) |
| `[JsonDerivedType(typeof(Card), "card")]`, `[JsonPolymorphic(...)]` | Class | [Derived types](usage.md#derived-types) that a value may be of |
| `[JsonExtensionData]` | Property, field | [Keeps the members that the type doesn't have](usage.md#json-you-dont-know) |

Any other attribute of that namespace is a compiler error, never ignored.

## Methods to read

For a type `Order`. If it is a struct, `Order?` is `Order` everywhere, and the document `null`
is an error.

| Static method | Reads |
| --- | --- |
| `Order? FromJson(ReadOnlySpan<byte> utf8Json)` | UTF-8 bytes. Also takes a `byte[]` and `"…"u8` |
| `Order? FromJson(ReadOnlyMemory<byte> utf8Json)` | The same |
| `Order? FromJson(in ReadOnlySequence<byte> utf8Json)` | UTF-8 bytes in several pieces |
| `Order? FromJson(string json)` | Text |
| `Order? FromJson(Stream utf8Json)` | A stream, to its end, a document of more than 1 MB in pieces |
| `bool TryFromJson(ReadOnlySpan<byte> utf8Json, out Order? value)` | UTF-8 bytes. `false` if the JSON is wrong, in place of an exception |
| `bool TryFromJson(ReadOnlySpan<byte> utf8Json, out Order? value, out JsonError error, out int bytePosition)` | The same, and says [what is wrong](#jsonerror) and where |
| `bool TryFromJson(string json, out Order? value)` | Text. `false` if the JSON is wrong |
| `bool TryFromJson(string json, out Order? value, out JsonError error, out int position)` | The same. The position is an index into the text |
| `Order?[]? FromJsonArray(ReadOnlySpan<byte> utf8Json)` | An array of values |
| `ValueTask<Order?> FromJsonAsync(Stream utf8Json, CancellationToken cancellationToken = default)` | A stream, to its end, a document of more than 1 MB in pieces |
| `ValueTask<Order?> FromJsonAsync(PipeReader utf8Json, CancellationToken cancellationToken = default)` | A pipe, to its end |
| `IAsyncEnumerable<Order?> FromJsonArrayAsync(Stream utf8Json, CancellationToken cancellationToken = default)` | An array, one element at a time |
| `IAsyncEnumerable<Order?> FromJsonLinesAsync(Stream utf8Json, CancellationToken cancellationToken = default)` | JSON lines, one value at a time |

A stream may begin with a byte order mark. No method closes the stream or completes the pipe.

`TryFromJson` is an extension member. It needs `using Odinson;` and C# 14. With C# 13, call
`JsonExtensions.TryFromJson`, which takes the same arguments.

[Generic code](usage.md#plug-odinson-into-a-server) calls `JsonExtensions.FromJson<T>(json)` for
every `T` with `where T : IJson<T>`. `FromJsonAsync` and the methods to write are there too.

## JsonError

What [`TryFromJson`](usage.md#without-exceptions) found. The numbers stay as they are. Later
versions may add values, so give a `switch` a default case.

| Value | Number | Meaning |
| --- | ---: | --- |
| `None` | 0 | There was no error |
| `UnexpectedEnd` | 1 | The JSON ends too early |
| `UnexpectedByte` | 2 | Something else is here than the type expects, such as a fraction for an `int` or `null` for a struct |
| `DataAfterValue` | 3 | There is more data after the JSON value |
| `TooDeep` | 4 | The JSON is nested more than 64 levels deep |
| `ControlCharacterInString` | 5 | A control character in a string is not escaped |
| `InvalidEscape` | 6 | An escape in a string is wrong |
| `InvalidText` | 7 | A string has invalid UTF-8 or half of a surrogate pair |
| `InvalidNumber` | 8 | This is not a number of the expected kind |
| `NumberOutOfRange` | 9 | The number does not fit the type |
| `InvalidValue` | 10 | The string does not have the form that the type needs, such as a date |
| `UnknownMember` | 11 | The type has no member of this name, and its attribute says that this is an error |
| `MissingMember` | 12 | The object lacks required members |
| `InvalidDerivedType` | 13 | The object doesn't say which derived type it is, says it twice, or says one that isn't listed |
| `ConverterFailed` | 14 | A converter can't use the value, or read too much or not enough. The place is the value, or behind it if the exception came from other JSON that the converter read |

## Methods to write

| Method | Writes to |
| --- | --- |
| `string ToJson()` | Text |
| `byte[] ToJsonUtf8Bytes()` | A new array of UTF-8 bytes |
| `void WriteJson(IBufferWriter<byte> output)` | A buffer that grows, such as `ArrayBufferWriter<byte>` or a `PipeWriter` |
| `void WriteJson(Stream output)` | A stream, a large document in parts of about 16 KB |
| `bool TryWriteJson(Span<byte> destination, out int bytesWritten)` | Your own memory. `false` if it is too small |
| `ValueTask WriteJsonAsync(Stream output, CancellationToken cancellationToken = default)` | A stream, a document of more than 1 MB in parts of about 240 KB |
| `ValueTask WriteJsonAsync(PipeWriter output, CancellationToken cancellationToken = default)` | A pipe, and flushes it |
| `static ValueTask WriteJsonArrayAsync(Stream output, IAsyncEnumerable<Order?> values, CancellationToken cancellationToken = default)` | A stream, as an array, while the values come |
| `static ValueTask WriteJsonLinesAsync(Stream output, IAsyncEnumerable<Order?> values, CancellationToken cancellationToken = default)` | A stream, one value on each line, while the values come |

Everything outside ASCII is escaped, and so are `<`, `>`, `&`, `'`, `+` and `` ` ``, as
System.Text.Json does it. The text is safe in HTML and any reader turns it back. A type with
[`UseRelaxedEscaping`](usage.md#text-that-isnt-english) writes most of it as it is, also as a part
of another type's JSON. Such text isn't safe in HTML.

`ReadJson` and `WriteJson(ref JsonWriter)` are what generated types call for each other. You
don't need them.

## JsonAny

Any JSON value, with all the methods above and these:

| | |
| --- | --- |
| `JsonValueKind Kind` | What it is. `Undefined` for `default(JsonAny)`, which holds nothing and can't be written |
| `JsonAny this[string name]` | A property. Throws `KeyNotFoundException` if there is none |
| `bool TryGetProperty(string name, out JsonAny value)` | The same without the exception. Of several with one name, the last |
| `JsonAny this[int index]` | An item of an array |
| `IEnumerable<JsonAny> Items` | All items of an array |
| `IEnumerable<KeyValuePair<string, JsonAny>> Properties` | All properties of an object, in their order |
| `GetString()`, `GetBoolean()`, `GetInt32()`, `GetInt64()`, `GetUInt64()`, `GetSingle()`, `GetDouble()`, `GetDecimal()` | The value. `GetString()` may return null |
| `T? GetValue<T>()` | A value of a `[Json]` type |
| `static JsonAny From(...)` | Makes one from a string, a `bool`, a number or a value of a `[Json]` type |
| `string ToString()` | The text of a string, and the JSON of everything else as it stood in the document |

If the value is of another kind, they throw a `JsonException`. Two values are equal if their
JSON is the same to the last space.

## In a converter

[A converter](usage.md#your-own-formats) is a class or struct with these two methods, where `T`
is the type of the member:

```
public static T Read(ref JsonReader reader)
public static void Write(ref JsonWriter writer, T value)
```

| `JsonReader` | |
| --- | --- |
| `PeekValueKind()` | What comes next, without reading it |
| `GetBoolean()`, `GetInt32()`, `GetInt64()`, `GetUInt64()`, `GetSingle()`, `GetDouble()`, `GetDecimal()` | One value of that type |
| `GetString()` | A string, or null |
| `TryGetNull()` | Reads `null` if it comes next, and says whether it did |
| `EnterObject()`, `NextProperty()` | Whether the object has a first, and a next, property |
| `GetPropertyName()` | The property's name in UTF-8. Its value comes next. Use the name before you read on |
| `EnterArray()`, `NextItem()` | Whether the array has a first, and a next, element |
| `GetValue<T>()` | A value of a type with `[Json]`. For a listed type: `Page<Order>.ReadJson(ref reader)` |
| `SkipValue()` | Passes over one value of any kind |

| `JsonWriter` | |
| --- | --- |
| `WriteBoolean`, `WriteNumber`, `WriteString`, `WriteNull` | One value |
| `WriteStartObject`, `WritePropertyName`, `WriteEndObject` | An object. After each name comes one value |
| `WriteStartArray`, `WriteEndArray` | An array |
| `WriteValue<T>(value)` | A value of a type with `[Json]`. For a listed type: `page.WriteJson(ref writer)`, or `WriteNull` |

`Page<Order>` stands for a type [in the list](usage.md#generic-types-and-types-of-other-libraries).
The other public methods of both types are for the generated code.

## Compiler messages

| | It means | What to do |
| --- | --- | --- |
| ODIN001 | The type with `[Json]`, or one around it, isn't `partial` | Add `partial` to the type that the message names |
| ODIN002 | The type can't have `[Json]`: it is static, generic, abstract without a list of derived types, a `ref struct`, a collection, or local to its file. In a list: it is there twice, has `[Json]` too, has no type arguments, or is an array, a tuple, an enum, an interface or a type of .NET | For a generic type, [list](usage.md#generic-types-and-types-of-other-libraries) each one that you use. For an abstract class, mark the derived class. For a collection of your own, use a `List<T>` or a `Dictionary<K, V>` as the member, or [a converter](usage.md#your-own-formats) |
| ODIN003 | A member's type, or one inside it, isn't supported | The message says what fits. A class or struct of yours: `[Json]`. A generic one, or one of another library: [the list](usage.md#generic-types-and-types-of-other-libraries). `object` and `dynamic`: [one of four ways](from-system-text-json.md#members-of-type-object). Any other type: [a converter](usage.md#your-own-formats) |
| ODIN004 | An attribute isn't supported yet | Remove it. The message names it |
| ODIN005 | There are several constructors, or none that is public | Mark one with `[JsonConstructor]`, or add one without parameters |
| ODIN006 | A constructor parameter has no member with its name and type | Rename the parameter or the property, or give both the same type |
| ODIN007 | Two members have the same name in JSON, or names that differ only in case where [that is ignored](usage.md#names-in-any-case) | Change one with `[JsonPropertyName]`, or leave it out with `[JsonIgnore]` |
| ODIN008 | A member with `[JsonInclude]` is private in a base class | Make it at least `protected` |
| ODIN009 | Information, not an error: a collection without a setter is written, but not read | Add a setter or `init`. If it is meant to be so, `[JsonIgnore(Condition = JsonIgnoreCondition.WhenReading)]` ends the message |
| ODIN010 | The project's C# is older than 13 | Set `<LangVersion>` to 13 or later, or remove it: .NET 10 projects have C# 14 |
| ODIN011 | A `required` member has `[JsonIgnore]` | C# needs a value for it. Remove `required` or the attribute |
| ODIN012 | The converter can't be used. The message says why | Give it [the two static methods](#in-a-converter), with exactly the type of the member |
| ODIN013 | `[JsonNumberHandling]` is on a member that has no numbers | Remove it. On a type it is for all numbers in it |
| ODIN014 | `[JsonExtensionData]` is on a member that can't be used for it. The message says why | Make it a `Dictionary<string, JsonAny>` with a getter and a setter |
| ODIN015 | The list of derived types can't be used. The message says why | Each type in it derives from the class with the list, has `[Json]`, isn't abstract and has a name of its own. With `InferClosedTypePolymorphism` the class is `closed` |
| ODIN016 | A type and one that it contains don't agree on `ReferenceHandler`, and a cycle is possible | Set `IgnoreCycles` on both, or on neither |
| ODIN017 | The `ReferenceHandler` isn't supported | Use `IgnoreCycles`, or System.Text.Json for `Preserve` |
| ODIN018 | `[Json]` is twice on a type, names another type there, or names none on an assembly | `[Json]` marks the type it is on. `[assembly: Json(typeof(Page<Order>))]` lists one |
| ODIN019 | The project lists a type, and its C# is older than 14 | Set `<LangVersion>` to 14 or later, or remove it: .NET 10 projects have C# 14 |
| ODIN020 | A warning: a listed type has a method of its own with the name of one of Odinson's, and C# calls that one | Call Odinson's in a type with `[Json]` that has the listed one as a member |
| ODIN021 | A condition of `Always` for all members of a type | Use another condition, or remove `[Json]` from the type |
| ODIN022 | A warning: `WhenWriting` or `WhenReading` is the `DefaultIgnoreCondition`, where System.Text.Json gives it no effect | From .NET 11 on, put `[JsonIgnore(Condition = ...)]` on the type. Before, on the members |
| ODIN023 | The name in `[JsonPropertyName]` has half of a surrogate pair, such as `"a\ud800"`, which JSON in UTF-8 can't hold | Write the whole pair, or another name |
| ODIN024 | A warning: `InferClosedTypePolymorphism` is on a class with `[JsonDerivedType]`, where it has no effect, as in System.Text.Json | Remove the one that you don't need |
