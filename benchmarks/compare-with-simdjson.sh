#!/usr/bin/env bash
# Two tests with simdjson, a fast JSON parser for C++ (https://github.com/simdjson/simdjson). "tweets" or "files" runs one of
# them, without either both are run.
# tweets: reads simdjson's twitter.json with Odinson, System.Text.Json and simdjson, and writes what it read, in turn, the C#
# ones with the JIT and as Native AOT. The C# ones write with the usual escapes and with UseRelaxedEscaping, which leaves text
# outside ASCII as it is, like simdjson. Prints the best time.
# files: the same with the four files and types of compare-with-rust.sh, and the mean of two seconds, as there.
# The C++ programs take their memory from mimalloc, as the Rust ones of compare-with-rust.sh do. With glibc's allocator most of
# the time of writing the tweets can go into getting the same memory from the system again and again.
# All of them have to get the same, also from what they wrote. Needs curl, git and a C++ compiler: g++, clang++ without it, or
# the one in CXX. ROUNDS says how often, SIMDJSON where simdjson.h, simdjson.cpp and the folder mimalloc are, if they are there
# already.
set -euo pipefail
benchmarks="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
here="$benchmarks/Odinson.SimdjsonBenchmarks"
race="$benchmarks/Odinson.RustBenchmarks"
tests="${1:-tweets files}"
version=v5.6.1
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT

files="${SIMDJSON:-$work}"
if [[ -z "${SIMDJSON:-}" ]]; then
  for file in singleheader/simdjson.h singleheader/simdjson.cpp; do
    curl -fsSL "https://raw.githubusercontent.com/simdjson/simdjson/$version/$file" -o "$work/$(basename "$file")"
  done

  # Nothing is compiled or read that isn't what this version had when the script was written.
  hash=(sha256sum)
  command -v sha256sum > /dev/null || hash=(shasum -a 256)
  (cd "$work" && "${hash[@]}" -c - >&2) <<'HASHES'
25a27e4e56907ce7a2dc13ad2a8d63a0bf25f2c45b863d570df7d2316de44e19  simdjson.h
0f45413c427dea646e85b4bf51e57afd21d076a1549f3fda016565e2e3b9c528  simdjson.cpp
HASHES

  # The version that the Rust programs are built with.
  git -c advice.detachedHead=false clone -q --depth 1 --branch v3.3.2 https://github.com/microsoft/mimalloc "$work/mimalloc"
  if [[ "$(git -C "$work/mimalloc" rev-parse HEAD)" != 30b2d9d89099bee08e9f67a1ffb3e12e7ba45227 ]]; then
    echo 'This is not the mimalloc it was.' >&2
    exit 1
  fi
fi
"$benchmarks/fetch-files.sh" "$work"

# On x64 all of them for processors with AVX2. Native AOT leaves it out otherwise, and simdjson's on-demand mode too.
processor=native
options=(${PUBLISH_OPTIONS:-})
if [[ "$(uname -m)" == x86_64 ]]; then
  processor=x86-64-v3
  options+=(-p:IlcInstructionSet=x86-64-v3)
fi

compiler="${CXX:-$(command -v g++ || command -v clang++)}"

"$compiler" -x c -O3 -march="$processor" -DNDEBUG -I "$files/mimalloc/include" -c "$files/mimalloc/src/static.c" -o "$work/mimalloc.o"

# compile <name>: the C++ program of that name.
compile() {
  "$compiler" -std=c++20 -O3 -march="$processor" -DNDEBUG -I "$files" -I "$files/mimalloc/include" \
    "$here/$1.cpp" "$files/simdjson.cpp" "$work/mimalloc.o" -o "$work/$1"
}

# build <project> <name> <option>...: with the JIT and as Native AOT.
build() {
  dotnet publish "$1" -c Release -o "$work/aot-$2" --use-current-runtime "${@:3}" -v q -nologo "${options[@]}" >&2
  dotnet build "$1" -c Release -o "$work/jit-$2" -p:PublishAot=false "${@:3}" -v q -nologo >&2
}

read_tweets() {
  local file="$work/twitter.json" run escaping operation library
  "$work/simdjson" checked "$file"
  "$work/simdjson" on-demand "$file"
  "$work/simdjson" write "$file"
  for run in 'Usual read' 'Usual write' 'Relaxed write'; do
    read -r escaping operation <<< "$run"
    for library in Odinson SystemTextJson; do
      echo "JIT: $(dotnet "$work/jit-$escaping/Odinson.SimdjsonBenchmarks.dll" "$library" "$operation" "$file")"
      echo "Native AOT: $("$work/aot-$escaping/Odinson.SimdjsonBenchmarks" "$library" "$operation" "$file")"
    done
  done
}

read_files() {
  local file library
  for file in twitter github_events products citm_catalog; do
    "$work/files" "$file" "$work/$file.json" | sed 's/^/C++: /'
    for library in Odinson SystemTextJson; do
      dotnet "$work/jit-files/Odinson.RustBenchmarks.dll" "$library" "$file" "$work/$file.json" | sed 's/^/JIT: /'
      "$work/aot-files/Odinson.RustBenchmarks" "$library" "$file" "$work/$file.json" | sed 's/^/Native AOT: /'
    done
  done
}

# repeat <function> <files>: all of them read the same from each file.
repeat() {
  for ((round = 0; round < ${ROUNDS:-6}; round++)); do
    "$1"
  done | tee "$work/times"
  if [[ "$(sed 's/.*sum //' "$work/times" | sort -u | wc -l)" != "$2" ]]; then
    echo 'They did not read the same.' >&2
    exit 1
  fi
}

if [[ "$tests" == *tweets* ]]; then
  compile simdjson
  build "$here" Usual -p:Escaping=Usual
  build "$here" Relaxed -p:Escaping=Relaxed
  repeat read_tweets 1
fi

if [[ "$tests" == *files* ]]; then
  compile files
  build "$race" files
  dotnet "$work/jit-files/Odinson.RustBenchmarks.dll" make-products "$work/dataset.json" "$work/products.json"
  repeat read_files 4
fi
