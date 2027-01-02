<p align="center"><img src="assets/odinson.svg" alt="Odinson: lightning-fast JSON for .NET" width="640"></p>

<h3 align="center">Every other JSON library is doomed.</h3>

<p align="center">Put <code>[Json]</code> on a type. Get the parser a performance expert would write for it.</p>

<p align="center">
<a href="https://www.nuget.org/packages/Odinson"><img src="https://img.shields.io/nuget/v/Odinson" alt="NuGet"></a>
<a href="LICENSE"><img src="https://img.shields.io/badge/license-MIT-blue" alt="License: MIT"></a>
</p>

```csharp
using Odinson;

[Json]
public partial record Order(int Id, string Customer, decimal Total);

Order? order = Order.FromJson(utf8Bytes);   // or a string, or a stream
order?.WriteJson(buffer);                   // or a stream
string? json = order?.ToJson();

Order? next = await Order.FromJsonAsync(stream);
await foreach (Order? each in Order.FromJsonArrayAsync(stream)) { }
```

```
dotnet add package Odinson
```

No options object. No context class. No reflection. The compiler writes plain C#
for exactly the types you marked, and you can step into every line of it.

New here? Start with [the documentation](#documentation).

<p align="center"><img src="assets/faster-and-smaller.svg" alt="Times with .NET 11 Native AOT on an Intel Core i7-7820HQ. Reading a tiny event takes 28 ns with Odinson and 288 ns with System.Text.Json; reading an order with eight lines 2.1 and 9.3 microseconds; writing the order 1.2 and 3.1 microseconds; reading a large object 59 and 203 microseconds. With the JIT, Odinson is 7.6, 4.3, 2.3 and 3.1 times faster at these. Reading the event allocates 24 bytes with Odinson and 104 with System.Text.Json; reading the order 1,944 and 3,576 bytes; reading a thousand orders 1,961 and 3,121 KB. A complete WebAssembly program that reads and writes 30 record types is 838 KB with Odinson and 4,371 KB with System.Text.Json when compiled for speed, and 381 and 2,018 KB when compiled for size, uncompressed." width="820"></p>

## The code you get

This is the reader for the `Order` above, exactly as Odinson generates it. Only the
namespaces are left out.

<!-- generated -->
```csharp
public static Order ReadJson(ref JsonReader reader)
{
    int valueId = default!;
    string valueCustomer = default!;
    decimal valueTotal = default!;
    if (reader.StartObject())
    {
        bool isFirst = reader.TryReadName("\"Id\":"u8);
        if (!isFirst)
            reader.ReadName();

        while (true)
        {
            if (isFirst)
            {
                isFirst = false;
                goto ReadId;
            }

            ReadOnlySpan<byte> name = reader.Name;
            switch (name.Length)
            {
                case 2:
                    if (SequenceEqual(name, "Id"u8))
                        goto ReadId;
                    break;
                case 5:
                    if (SequenceEqual(name, "Total"u8))
                        goto ReadTotal;
                    break;
                case 8:
                    if (SequenceEqual(name, "Customer"u8))
                        goto ReadCustomer;
                    break;
            }

            if (reader.SkipToName(0x20080800000000))
                continue;
            break;

            ReadId:
            {
                valueId = (int)reader.ReadSigned(int.MaxValue);
            }
            if (!reader.TryReadName(",\"Customer\":"u8))
                goto Next;

            ReadCustomer:
            {
                valueCustomer = reader.ReadStringOrNull();
            }
            if (!reader.TryReadName(",\"Total\":"u8))
                goto Next;

            ReadTotal:
            {
                valueTotal = reader.ReadDecimal();
            }

            Next:
            if (!reader.NextName(0x20080800000000))
                break;
        }
    }

    if (reader.Failed)
        return default!;
    var result = new Order(valueId, valueCustomer, valueTotal);
    return result;
}
```

It tries the property that should come next first. JSON in the usual order goes from label
to label and never reaches the `switch`. Nothing is looked up or boxed, and the `JsonReader`
it calls finds the end of a string and skips what you don't need many bytes at a time, with
SIMD.

<details>
<summary>The writer</summary>

<!-- generated -->
```csharp
public void WriteJson(ref JsonWriter writer)
{
    if (!writer.PutStart((byte)'{'))
        return;

    {
        writer.PutRaw("\"Id\":"u8);
        writer.PutSigned(this.Id);
    }
    {
        writer.PutRaw(",\"Customer\":"u8);
        writer.PutStringOrNull(this.Customer);
    }
    {
        writer.PutRaw(",\"Total\":"u8);
        writer.PutDecimal(this.Total);
    }

    writer.PutEnd((byte)'}');
}
```

</details>

To read the code for your own types, go to the definition of `FromJson` in your editor, or
set `EmitCompilerGeneratedFiles` to `true` in the project and look in its `obj` folder.

## Less work, less time

JSON arrives as UTF-8. Odinson reads the bytes where they are and puts the values
straight into your object, with no converters, metadata or lookups in between.

Against System.Text.Json (STJ) with its source generator, Odinson is 1.95 to 10.4 times faster
here, on .NET 11 with the JIT and as Native AOT:

| Apple M1 | JIT: STJ | Odinson | Faster | Native AOT: STJ | Odinson | Faster |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Read a tiny event | 106 ns | **15.6 ns** | 6.8× | 144 ns | **15.4 ns** | 9.3× |
| Write it | 26 ns | **12.3 ns** | 2.1× | 32 ns | **13.1 ns** | 2.5× |
| Read an order with eight lines | 3.5 µs | **0.83 µs** | 4.3× | 4.7 µs | **1.0 µs** | 4.5× |
| Write it | 1.1 µs | **0.50 µs** | 2.3× | 1.5 µs | **0.75 µs** | 2.0× |
| Read a large object, 79 properties in 31 KB | 68 µs | **25 µs** | 2.7× | 101 µs | **31 µs** | 3.3× |
| Write it | 33 µs | **14 µs** | 2.3× | 45 µs | **20 µs** | 2.3× |
| Read a discussion, replies 60 levels deep, 13 KB | 39 µs | **9.3 µs** | 4.1× | 52 µs | **11 µs** | 4.8× |
| Write it | 8.3 µs | **4.1 µs** | 2.0× | 12 µs | **5.5 µs** | 2.2× |
| Read a hundred messages in Japanese, 36 KB | 135 µs | **50 µs** | 2.7× | 166 µs | **54 µs** | 3.1× |
| Write them | 32 µs | **10 µs** | 3.2× | 42 µs | **13 µs** | 3.2× |

| Intel i7 | JIT: STJ | Odinson | Faster | Native AOT: STJ | Odinson | Faster |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Read a tiny event | 209 ns | **28 ns** | 7.6× | 288 ns | **28 ns** | 10.4× |
| Write it | 49 ns | **25 ns** | 1.95× | 61 ns | **24 ns** | 2.5× |
| Read an order with eight lines | 7.0 µs | **1.6 µs** | 4.3× | 9.3 µs | **2.1 µs** | 4.5× |
| Write it | 2.2 µs | **0.98 µs** | 2.3× | 3.1 µs | **1.2 µs** | 2.5× |
| Read a large object, 79 properties in 31 KB | 149 µs | **49 µs** | 3.1× | 203 µs | **59 µs** | 3.4× |
| Write it | 66 µs | **27 µs** | 2.4× | 92 µs | **34 µs** | 2.7× |
| Read a discussion, replies 60 levels deep, 13 KB | 76 µs | **16 µs** | 4.8× | 101 µs | **19 µs** | 5.2× |
| Write it | 16 µs | **7.6 µs** | 2.1× | 22 µs | **8.1 µs** | 2.7× |
| Read a hundred messages in Japanese, 36 KB | 202 µs | **74 µs** | 2.7× | 265 µs | **86 µs** | 3.1× |
| Write them | 64 µs | **19 µs** | 3.3× | 69 µs | **22 µs** | 3.1× |

The JIT was warm: it had compiled everything again with what it learned while the program ran.
Native AOT has no such second chance, so most numbers are higher there, for both libraries.
Both libraries stop at 64 levels, so 60 is close to the deepest that either of them takes.

[All numbers](benchmarks/README.md#records) include a thousand orders and objects inside
objects, which Odinson reads up to 13.7 times faster.

## In a real web server

The JSON test of [HTTP Arena](https://github.com/http-arena/HttpArena), which compares web frameworks:
each request takes items from a list, multiplies a price and sends the result as JSON. The server is
ASP.NET Core on .NET 11, and only the JSON library changes. Both send the same bytes.

| Requests a second | System.Text.Json | Odinson | |
| --- | ---: | ---: | ---: |
| Intel i7, 50 items in 8 KB | 29,900 | **57,100** | 1.9× |
| Apple M1, 50 items in 8 KB | 90,400 | **153,000** | 1.7× |
| Intel i7, 5 items | 79,700 | **103,300** | 1.3× |
| Apple M1, 5 items | 229,800 | **272,700** | 1.2× |

With 50 items the server needs 48% less processor time for each request on the i7, and 41% less on
the M1. The more JSON a server sends, the more it gains. One that waits for a database gains less.

[One small class](docs/usage.md#plug-odinson-into-a-server) is all it takes. Run the test yourself with
[`measure-web-server.sh`](benchmarks/measure-web-server.sh).

## Measured against simdjson

[simdjson](https://github.com/simdjson/simdjson) is the C++ library that made parsing
gigabytes of JSON per second famous. This is its own test file: 632 KB from Twitter, of which
the program wants a small part of each of 100 tweets. Each library fills the same objects,
and then writes them as JSON.

| Read the file | Apple M1 | Intel i7 |
| --- | ---: | ---: |
| simdjson in C++, the whole document checked | 213 µs | 326 µs |
| **Odinson, JIT** | **268 µs** | **362 µs** |
| **Odinson, Native AOT** | **292 µs** | **413 µs** |
| System.Text.Json, JIT | 772 µs | 1,152 µs |
| System.Text.Json, Native AOT | 1,050 µs | 1,600 µs |
| simdjson on demand, skipped parts not checked | 148 µs | 213 µs |

| Write the same 82 KB | Apple M1 | Intel i7 |
| --- | ---: | ---: |
| simdjson in C++ | 20 µs | 22 µs |
| **Odinson, JIT** | **33 µs** | **52 µs** |
| **Odinson, Native AOT** | **38 µs** | **57 µs** |
| System.Text.Json, JIT | 65 µs | 143 µs |
| System.Text.Json, Native AOT | 77 µs | 168 µs |

simdjson was compiled with gcc and `-O3`: 15.3 on the M1, 15.2 on the i7.

Writing, simdjson is ahead: it copies text that is UTF-8 already, and it writes into memory it
has, where the C# libraries return a new array. Its numbers for writing are with the mimalloc
allocator. With the one of Linux it takes 117 µs on the i7, because that gives the large buffer
back each time. An earlier version of this page had such a number and called Odinson twice as fast,
which was wrong. Here both of them write the letters as they are, as simdjson does. In
Odinson that is [`UseRelaxedEscaping`](docs/usage.md#text-that-isnt-english). They write 82,118
bytes and simdjson 81,927, because they still escape the emoji. By default both escape them as `\u`
codes, which makes 131 KB of the same tweets. Odinson then takes 58 µs on the M1 and 139 µs on
the i7 with the JIT, and System.Text.Json 126 µs and 260 µs.

Why doesn't Odinson read as fast?

- **Text.** A C# string is UTF-16 and JSON is UTF-8, so Odinson converts every string that you
  keep. C++ copies the bytes as they are. With the JIT that is about half of the difference
  on the M1 and all of it on the i7.
- **The loop.** The rest is how the reading is built. simdjson first lists where everything in
  the document is, and then picks from the list. Odinson finds its way while it reads, and
  needs no memory for a list.

The last row of the first table is no fair race. On demand, simdjson accepts a document that is
broken in a part you didn't ask for. Odinson rejects it, as System.Text.Json does. One check
only simdjson makes, in the first row: that the text you skip is valid UTF-8.

Run it yourself with [`compare-with-simdjson.sh`](benchmarks/compare-with-simdjson.sh).

## Measured against Rust

[serde_json](https://github.com/serde-rs/json) is the JSON library nearly every Rust program uses,
and [sonic-rs](https://github.com/cloudwego/sonic-rs) is a faster one built on SIMD. Each library
fills the same types from four files and then writes what it read.

On an Intel i7, in microseconds:

| | Odinson | sonic-rs | serde_json | System.Text.Json |
| --- | ---: | ---: | ---: | ---: |
| Read 100 tweets, some of the members (632 KB) | **377** | 435 | 885 | 1,189 |
| Write those tweets (82 KB) | 56 | **40** | 88 | 151 |
| Read GitHub events (65 KB) | **39** | 43 | 69 | 120 |
| Write them (17 KB) | **9.2** | 10.9 | 20.5 | 24.5 |
| Read 50 products (8 KB) | **14.8** | 22.6 | 33.6 | 55.3 |
| Write them | **7.6** | 13.2 | 12.9 | 28.1 |
| Read a ticket catalog (1.7 MB) | 1,858 | **1,319** | 2,760 | 5,031 |
| Write it (500 KB) | 586 | 563 | **543** | 2,041 |

On an Apple M1:

| | Odinson | sonic-rs | serde_json | System.Text.Json |
| --- | ---: | ---: | ---: | ---: |
| Read 100 tweets, some of the members | **272** | 387 | 454 | 778 |
| Write those tweets | 34 | **29** | 49 | 66 |
| Read GitHub events | **28** | 37 | 41 | 79 |
| Write them | **4.8** | 8.2 | 12.7 | 12.1 |
| Read 50 products | **7.8** | 13.4 | 17.0 | 27.3 |
| Write them | **3.9** | 8.3 | 10.1 | 13.1 |
| Read a ticket catalog | 1,465 | **842** | 1,361 | 2,796 |
| Write it | **264** | 519 | 624 | 942 |

Odinson is ahead of serde_json in 14 of the 16 tests, of sonic-rs in 11, and of System.Text.Json
in all of them. The catalog is where it has work to do: most of that file is indentation and
short lists, which sonic-rs goes through many bytes at a time.

<details>
<summary>How these were measured, and Native AOT</summary>

- **C#:** .NET 11.0.1 with the JIT, after warm-up. Each number is the mean of two seconds of work, so
  the garbage collector's share is in it, and the median of seven such runs.
- **Rust:** serde_json 1.0.158 and sonic-rs 0.5.13, rustc 1.100.1, compiled for the processor at hand with link-time
  optimization and the mimalloc allocator. The types own their text, as C# types do. When they borrow it
  from the file instead, Rust reads the products 10 to 18% faster and the rest at most 10%.
  Odinson stays ahead wherever it is ahead in the tables.
- **Native AOT:** Odinson takes 5 to 26% longer than with the JIT, and System.Text.Json 16 to 41%. The score against serde_json
  is the same.
- **The same work:** all libraries get the same data from each file and from what they wrote. Text outside ASCII is
  written as it is, which is [`UseRelaxedEscaping`](docs/usage.md#text-that-isnt-english) in Odinson.
- **The files:** tweets, [GitHub events](https://github.com/simdjson/simdjson-data) and the ticket catalog are test files of
  simdjson. The products are from [HTTP Arena](https://github.com/http-arena/HttpArena).

Run it yourself with [`compare-with-rust.sh`](benchmarks/compare-with-rust.sh).

</details>

## Less garbage

Reading allocates your objects and little else. The bytes allocated for each operation:

| | System.Text.Json | Odinson | The result alone |
| --- | ---: | ---: | ---: |
| Read a tiny event | 104 | **24** | 24 |
| Read an order with eight lines | 3,576 | **1,944** | 1,888 |
| Read a large object | 54,600 | **54,056** | 50,392 |
| Read a discussion, replies 60 levels deep | 51,112 | **25,136** | 25,136 |
| Read a thousand orders | 3,121,216 | **1,960,688** | 1,896,320 |
| Write any of them to a buffer | 0 | 0 | |

What Odinson allocates beyond the result are lists that grow while they are read. The types
are records, except the large object. With plain classes both allocate
[about the same for a tiny event and a thousand orders](benchmarks/README.md#classes-instead-of-records).

## A fraction of the size

Made for WebAssembly, Native AOT and anywhere else you ship every byte. The size of a
complete WebAssembly program that reads and writes 10 or 30 different record types, with 3
to 12 members each:

| | System.Text.Json | Odinson | Smaller |
| --- | ---: | ---: | ---: |
| 10 types, compiled for speed (`-O3`) | 2,763 KB | **657 KB** | 4.2× |
| 30 types, compiled for speed | 4,371 KB | **838 KB** | 5.2× |
| 10 types, compiled for size (`-Oz`) | 1,342 KB | **320 KB** | 4.2× |
| 30 types, compiled for size | 2,018 KB | **381 KB** | 5.3× |

Without JSON the same program is 52 to 58 KB at `-O3` and 32 to 36 KB at `-Oz`.

Each further type adds about 9 KB at `-O3` and 3 KB at `-Oz`. With System.Text.Json it
adds 80 KB and 34 KB.

<details>
<summary>How these were measured</summary>

- **Versions:** .NET 11.0.1 for the times, [NetWasm](https://github.com/zion-sati/NetWasm)
  0.18.1 for WebAssembly, run in Wasmtime 50.0.1. System.Text.Json is the one that comes
  with each.
- **Times:** from UTF-8 bytes to the object and from the object to a buffer that is used
  again, on an Apple M1 and an Intel Core i7-7820HQ, both in a Linux virtual machine with
  nothing else running. The median of six runs, each of which gives its best round. How far
  the runs are apart is [beside all the numbers](benchmarks/README.md#records).
- **JIT:** .NET's default settings. Each program first ran until the JIT had compiled nothing
  for half a second, so its last code is measured, optimized with the profile of the run.
- **Native AOT:** compiled for speed. On the i7 with `IlcInstructionSet=x86-64-v3`, which
  [lets it use AVX2](docs/usage.md#native-aot-and-trimming). The default for x64 is slower:
  the file from Twitter takes Odinson 514 µs instead of 413 µs. ARM64 needs no setting.
- **simdjson:** 5.6.1, compiled with gcc 15 and `-O3`, for the M1 and for `x86-64-v3`. Both of
  its modes look for the members in the order of the file, which suits them best. Here all
  libraries write into new memory each time, as in simdjson's own test, and the numbers are
  the median of 14 runs.
- **Records and classes:** the types are positional records, like the example at the top. Only
  the large object and the messages are classes. A message has members that its type doesn't
  have, which both libraries pass over. With plain classes System.Text.Json is faster and allocates
  less, and Odinson is 1.98 to 9.3 times faster:
  [the numbers for classes](benchmarks/README.md#classes-instead-of-records).
- **Order of properties:** they come in the order of the class, as both libraries write them,
  and Odinson looks for the next one first. When they come in another order, reading the
  large object takes Odinson 24 to 36% longer: 34 µs on the M1 and 64 µs on the i7 with the
  JIT, 39 and 73 µs as Native AOT. That is still 2.0 to 2.8 times faster than System.Text.Json,
  which hardly minds the order.
- **Allocations:** what .NET counts for the thread during one operation, the same on both
  machines, with the JIT and as Native AOT. The result alone is what stays in memory when
  only the object is kept.
- **Size:** uncompressed modules, from `measure-size.sh`. The members are numbers, text,
  dates, GUIDs, enums, lists and a nested record, in a different selection and order for each
  type. If the types were alike, the compiler would merge their code and the numbers would
  look better than your program's.
- **Compressed size:** with Brotli 11, 133 KB against 300 KB for 10 types compiled for speed
  and 144 KB against 336 KB for 30, and 105 KB against 246 KB and 112 KB against 277 KB
  compiled for size. System.Text.Json repeats much of its code for each type, which
  compresses well.
- Both versions of each program do the same work and print the same results.

</details>

## Everything you need, nothing you don't

**Your types as they are.** Classes, records and structs, constructors, `required` and
`init` members, nullable values, enums as numbers or names, numbers in strings, arrays,
lists, sets, dictionaries and the usual values from `decimal` to `DateTimeOffset`, `Guid`
and `Uri`.

**Types you can't touch.** [One line](docs/usage.md#generic-types-and-types-of-other-libraries)
adds the same methods to a generic type, a list, or a class from another library:

```csharp
[assembly: Json(typeof(Page<Order>))]
```

**Derived types.** `[JsonDerivedType]` on a base class says which types there are. The
member that names the type may stand anywhere in the object. A
[`closed` class](docs/usage.md#closed-classes) of C# 15 needs no such list.

**JSON you don't know.** [`JsonAny`](docs/usage.md#json-you-dont-know) holds a value of
any shape. With `[JsonExtensionData]` a type keeps the members that it doesn't know, and
writes them again.

**Objects that know their parent.** A cycle is an error, as in System.Text.Json. With
[`IgnoreCycles`](docs/usage.md#objects-that-contain-themselves) on the type it is null.

**Streams of any length.** `FromJsonArrayAsync` and `FromJsonLinesAsync` read one element
at a time and hold no more than that. `WriteJsonArrayAsync` and `WriteJsonLinesAsync` send
elements while they come. The collections of a single object of more than 1 MB are
[read and written in pieces](docs/usage.md#async), so its JSON need not be in memory as a whole.

**Wrong JSON without exceptions.** [`TryFromJson`](docs/usage.md#without-exceptions) says with
its result whether it worked, and if you like also what is wrong and at which byte.

**Your server's own serializer.** [One small generic class](docs/usage.md#plug-odinson-into-a-server)
puts Odinson behind any interface for serializers, and there are
[samples](samples) for ASP.NET Core with handlers and controllers that take your types.

**The attributes you know.** `[JsonPropertyName]`, `[JsonIgnore]`, `[JsonInclude]`,
`[JsonRequired]`, `[JsonConstructor]`, `[JsonPropertyOrder]`, `[JsonNumberHandling]`,
`[JsonUnmappedMemberHandling]` and [the others](docs/reference.md#the-attribute) from
`System.Text.Json.Serialization` mean the same here.
For camelCase names, say it once on the type:

```csharp
[Json(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
public partial record Line(string Sku, int Quantity);
```

**No silent surprises.** If Odinson can't handle something in a type, you get a compiler
error at that member, not wrong data at run time.

**Pay for what you use.** A feature that a type doesn't ask for adds no code to your
program.

## Should I use it?

| Odinson is for you if | Stay with System.Text.Json if |
| --- | --- |
| You know your types when you build | You serialize types you only meet at run time |
| You want lower CPU use, or to pay less for infrastructure | You need [an option that Odinson doesn't have](docs/from-system-text-json.md#what-to-replace-by-what) |
| You ship Native AOT, WebAssembly, or care about startup and size | It is already fast enough for you |

It needs .NET 10 or later, and C# 13 or later. [The design](docs/design.md) says what
happens for every kind of input: Odinson follows the defaults of System.Text.Json.

Missing something you can't live without?
[Tell us in an issue](https://github.com/zion-sati/Odinson/issues). Now is the best
time to shape it.

## Your own formats

A converter is two static methods. The generated code calls them directly, so your format
is as fast as a built-in one:

```csharp
[JsonConverter(typeof(CelsiusConverter))]
public readonly record struct Celsius(double Degrees);

public static class CelsiusConverter
{
    public static Celsius Read(ref JsonReader reader) => new(reader.GetDouble());

    public static void Write(ref JsonWriter writer, Celsius value) => writer.WriteNumber(value.Degrees);
}
```

Put `[JsonConverter]` on the type, or on one property to change only that one. Objects,
arrays and errors are in [the documentation](docs/usage.md#your-own-formats).

## Documentation

| Guide | What you find there |
| --- | --- |
| [Your first type](docs/usage.md#your-first-type) | From an empty project to JSON and back |
| [How to do each thing](docs/usage.md) | Every feature, each with code to copy |
| [Moving from System.Text.Json](docs/from-system-text-json.md) | The steps, what to replace by what, and what is different |
| [ASP.NET Core](docs/usage.md#aspnet-core) | Reading and writing request bodies, with minimal APIs or controllers |
| [Native AOT and trimming](docs/usage.md#native-aot-and-trimming) | The settings that make it fastest |
| [API and compiler messages](docs/reference.md) | Every option, attribute and method, and what to do about each `ODIN` message |
| [Samples](samples) | Small projects to run: console, streams, ASP.NET Core, `HttpClient`, Native AOT and WebAssembly |
| [The design](docs/design.md) | How Odinson works inside, and why |

## Why "Odinson"?

Java has Jackson. Google has Gson. .NET gets the one with the lightning.

And the doom? We expect the Odinson to beat it in the sequel. No spoilers, only
benchmarks.

## License

[MIT](LICENSE)
