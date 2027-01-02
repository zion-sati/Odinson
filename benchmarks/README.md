# Benchmarks

Odinson and System.Text.Json do the same work here with the same types, and both print the same results. What is measured
and on which machines is explained in the [README](../README.md#less-work-less-time).

- `count-instructions.sh` counts the instructions of each operation as Native AOT and prints its best time.
- `count-instructions-netwasm.sh` counts them on WebAssembly with NetWasm.
- `measure-size.sh` builds programs with 10 and 30 types and prints their sizes.
- `compare-with-simdjson.sh` runs two tests with [simdjson](https://github.com/simdjson/simdjson), a fast JSON parser for C++,
  with the JIT and as Native AOT. `tweets` reads simdjson's `twitter.json` and writes what it read, with both libraries and with
  simdjson. Both libraries write twice: with their usual escapes, and with the letters as they are, as simdjson writes them.
  `files` does the same with the four files of `compare-with-rust.sh`, and prints the mean of two seconds as it does. The C++
  programs use the mimalloc allocator, as the Rust programs do. glibc's own made simdjson take five times as long to write the
  tweets on the i7.
- `compare-with-rust.sh` reads four files and writes what it read, with both libraries and with serde_json and sonic-rs, two JSON
  libraries for Rust, with the JIT and as Native AOT. It prints the mean of two seconds of work, so the garbage collector's share is in it.
- `fetch-files.sh` gets the files that these two read. They call it themselves.
- `measure-web-server.sh` counts the requests that an ASP.NET Core server answers a second with each library. The server has half
  of the cores and the client the other half: two and two on the i7, three and three on the M1. The numbers in the README are the
  medians of five runs of 15 seconds, each with a new server, after 12 seconds of warm-up.

To time the operations with the JIT, build `Odinson.NativeBenchmarks` with `-p:PublishAot=false` and start it with the name of
an operation and how often a round repeats it, such as `ReadOrderOdinson 40000`.

## Records

Each number is the median of six runs, with a warm JIT and as Native AOT. On the i7, Native AOT was built with
`IlcInstructionSet=x86-64-v3`. STJ is System.Text.Json with its source generator.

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
| Read 60 objects, each inside the one before | 17 µs | **1.6 µs** | 11.0× | 21 µs | **1.8 µs** | 11.5× |
| Write them | 2.5 µs | **0.93 µs** | 2.7× | 3.0 µs | **1.0 µs** | 2.9× |
| Read a thousand orders | 3.8 ms | **1.1 ms** | 3.6× | 5.1 ms | **1.2 ms** | 4.1× |
| Write them | 1.1 ms | **0.51 ms** | 2.1× | 1.5 ms | **0.75 ms** | 1.96× |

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
| Read 60 objects, each inside the one before | 31 µs | **2.5 µs** | 12.5× | 39 µs | **2.8 µs** | 13.7× |
| Write them | 4.6 µs | **1.2 µs** | 3.7× | 5.5 µs | **1.3 µs** | 4.3× |
| Read a thousand orders | 7.6 ms | **2.0 ms** | 3.9× | 10 ms | **2.4 ms** | 4.2× |
| Write them | 2.2 ms | **1.0 ms** | 2.2× | 3.1 ms | **1.2 ms** | 2.4× |

Odinson's six runs agree within 7% on the M1 and 14% on the i7. System.Text.Json's agree within 23% and 16%, except two on the
M1 as Native AOT: one for writing the tiny event took two and a half times as long, and one for writing an order half as long
again. The medians hardly depend on them.

## Classes instead of records

The types above are positional records, like the example at the top of the README. For those System.Text.Json first collects
the constructor's arguments, which takes time and memory. A plain class with settable properties spares it that, so there
Odinson is 1.98 to 9.3 times faster. `-p:Types=Classes` builds the same benchmarks with classes:

| Apple M1 | JIT: STJ | Odinson | Faster | Native AOT: STJ | Odinson | Faster |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Read a tiny event | 63 ns | **17.2 ns** | 3.7× | 92 ns | **14.8 ns** | 6.2× |
| Write it | 26 ns | **12.4 ns** | 2.1× | 32 ns | **13.1 ns** | 2.5× |
| Read an order with eight lines | 2.6 µs | **0.87 µs** | 3.0× | 3.7 µs | **1.0 µs** | 3.5× |
| Write it | 1.1 µs | **0.50 µs** | 2.2× | 1.5 µs | **0.75 µs** | 2.1× |
| Read a large object, 79 properties in 31 KB | 69 µs | **25 µs** | 2.8× | 100 µs | **31 µs** | 3.3× |
| Write it | 33 µs | **14 µs** | 2.3× | 45 µs | **20 µs** | 2.3× |
| Read a discussion, replies 60 levels deep, 13 KB | 29 µs | **10 µs** | 2.9× | 40 µs | **11 µs** | 3.6× |
| Write it | 8.3 µs | **4.1 µs** | 2.0× | 11 µs | **4.8 µs** | 2.4× |
| Read a hundred messages in Japanese, 36 KB | 135 µs | **50 µs** | 2.7× | 165 µs | **54 µs** | 3.1× |
| Write them | 32 µs | **10 µs** | 3.2× | 43 µs | **13 µs** | 3.3× |
| Read 60 objects, each inside the one before | 9.5 µs | **1.6 µs** | 5.9× | 13 µs | **1.8 µs** | 7.5× |
| Write them | 2.5 µs | **0.93 µs** | 2.7× | 3.0 µs | **1.0 µs** | 2.9× |
| Read a thousand orders | 2.7 ms | **1.1 ms** | 2.5× | 3.9 ms | **1.3 ms** | 3.1× |
| Write them | 1.1 ms | **0.51 ms** | 2.2× | 1.5 ms | **0.75 ms** | 1.98× |

| Intel i7 | JIT: STJ | Odinson | Faster | Native AOT: STJ | Odinson | Faster |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Read a tiny event | 125 ns | **27 ns** | 4.6× | 185 ns | **27 ns** | 6.8× |
| Write it | 48 ns | **23 ns** | 2.1× | 61 ns | **23 ns** | 2.6× |
| Read an order with eight lines | 5.2 µs | **1.6 µs** | 3.2× | 7.5 µs | **2.1 µs** | 3.5× |
| Write it | 2.2 µs | **0.98 µs** | 2.3× | 3.1 µs | **1.2 µs** | 2.5× |
| Read a large object, 79 properties in 31 KB | 147 µs | **48 µs** | 3.0× | 204 µs | **59 µs** | 3.4× |
| Write it | 67 µs | **27 µs** | 2.5× | 91 µs | **34 µs** | 2.7× |
| Read a discussion, replies 60 levels deep, 13 KB | 58 µs | **16 µs** | 3.6× | 81 µs | **20 µs** | 4.0× |
| Write it | 16 µs | **7.5 µs** | 2.1× | 22 µs | **7.9 µs** | 2.8× |
| Read a hundred messages in Japanese, 36 KB | 201 µs | **74 µs** | 2.7× | 270 µs | **85 µs** | 3.2× |
| Write them | 66 µs | **19 µs** | 3.4× | 67 µs | **23 µs** | 3.0× |
| Read 60 objects, each inside the one before | 17 µs | **2.5 µs** | 7.0× | 26 µs | **2.8 µs** | 9.3× |
| Write them | 4.6 µs | **1.2 µs** | 3.7× | 5.6 µs | **1.3 µs** | 4.4× |
| Read a thousand orders | 5.7 ms | **1.9 ms** | 3.0× | 7.7 ms | **2.4 ms** | 3.2× |
| Write them | 2.2 ms | **0.97 ms** | 2.3× | 3.1 ms | **1.3 ms** | 2.4× |

The large object and the messages are classes in all tables. Here Odinson's six runs agree within 22% on the M1 and
17% on the i7, and System.Text.Json's within 24% and 9%, except one on the M1 as Native AOT, for writing the tiny event.

The bytes allocated:

| | System.Text.Json | Odinson |
| --- | ---: | ---: |
| Read a tiny event | 24 | 24 |
| Read an order with eight lines | 2,528 | **2,056** |
| Read a large object | 54,600 | **54,056** |
| Read a discussion, replies 60 levels deep | 41,960 | **27,952** |
| Read a thousand orders | 2,073,192 | 2,072,720 |
| Write any of them to a buffer | 0 | 0 |
