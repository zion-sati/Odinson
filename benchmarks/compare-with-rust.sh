#!/usr/bin/env bash
# Reads four files with Odinson, System.Text.Json and two JSON libraries for Rust, serde_json (https://github.com/serde-rs/json)
# and sonic-rs (https://github.com/cloudwego/sonic-rs), and writes what it read, in turn, the C# ones with the JIT and as Native
# AOT. All of them have to get the same, also from what they wrote. Rust is compiled for this processor, with link-time
# optimization and the mimalloc allocator. Needs curl, .NET 11 and Rust. ROUNDS says how often.
set -euo pipefail
here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)/Odinson.RustBenchmarks"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT

"$(dirname "$here")/fetch-files.sh" "$work"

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
