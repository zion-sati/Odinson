#!/usr/bin/env bash
# Reads four files with Odinson, System.Text.Json and two JSON libraries for Rust, serde_json (https://github.com/serde-rs/json)
# and sonic-rs (https://github.com/cloudwego/sonic-rs), and writes what it read, in turn, the C# ones with the JIT and as Native
# AOT. All of them have to get the same, also from what they wrote. Rust is compiled for this processor, with link-time
# optimization and the mimalloc allocator. Needs curl, .NET 11 and Rust. ROUNDS says how often.
set -euo pipefail
here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)/Odinson.RustBenchmarks"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT

github=https://raw.githubusercontent.com
curl -fsSL "$github/simdjson/simdjson/v5.6.1/jsonexamples/twitter.json" -o "$work/twitter.json"
curl -fsSL "$github/simdjson/simdjson/v5.6.1/jsonexamples/citm_catalog.json" -o "$work/citm_catalog.json"
curl -fsSL "$github/simdjson/simdjson-data/1968b86207384429fe6aa3fee88b99d45cecf688/jsonexamples/github_events.json" -o "$work/github_events.json"
curl -fsSL "$github/http-arena/HttpArena/0e414162bf3e03f26460aaf62b9efcf63a28ccd2/data/dataset.json" -o "$work/dataset.json"
hash=(sha256sum)
command -v sha256sum > /dev/null || hash=(shasum -a 256)
(cd "$work" && "${hash[@]}" -c - >&2) <<'HASHES'
30721e496a8d73cfc50658923c34eb2c0fbe15ee6835005e43ee624d8dedf200  twitter.json
a73e7a883f6ea8de113dff59702975e60119b4b58d451d518a929f31c92e2059  citm_catalog.json
c9eebb2cf2d46649059e9d48700919bacb3e8e0fb58452065a1a9de7778fd22e  github_events.json
210c0a3cfc79337861239410dcc5fece53264f068e8dafa88e6b9029edd87559  dataset.json
HASHES

# On x64 Native AOT leaves out AVX2 otherwise.
options=(${PUBLISH_OPTIONS:-})
if [[ "$(uname -m)" == x86_64 ]]; then
  options+=(-p:IlcInstructionSet=x86-64-v3)
fi

dotnet publish "$here" -c Release -o "$work/aot" --use-current-runtime -v q -nologo "${options[@]}" >&2
dotnet build "$here" -c Release -o "$work/jit" -p:PublishAot=false -v q -nologo >&2
RUSTFLAGS='-C target-cpu=native' cargo build --release --locked --manifest-path "$here/rust/Cargo.toml" --target-dir "$work/rust" >&2
dotnet "$work/jit/Odinson.RustBenchmarks.dll" make-products "$work/dataset.json" "$work/products.json"

for ((round = 0; round < ${ROUNDS:-7}; round++)); do
  for file in twitter github_events products citm_catalog; do
    for library in Odinson SystemTextJson; do
      dotnet "$work/jit/Odinson.RustBenchmarks.dll" "$library" "$file" "$work/$file.json" | sed 's/^/JIT: /'
      "$work/aot/Odinson.RustBenchmarks" "$library" "$file" "$work/$file.json" | sed 's/^/Native AOT: /'
    done
    for library in serde_json sonic_rs; do
      "$work/rust/release/rust-benchmarks" "$library" "$file" "$work/$file.json" | sed 's/^/Rust: /'
    done
  done
done | tee "$work/times"

if [[ "$(sed 's/.*sum //' "$work/times" | sort -u | wc -l)" != 4 ]]; then
  echo 'They did not read the same.' >&2
  exit 1
fi
