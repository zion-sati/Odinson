#!/usr/bin/env bash
# Reads simdjson's twitter.json with Odinson, System.Text.Json and simdjson, a fast JSON parser for C++
# (https://github.com/simdjson/simdjson), and writes what it read, in turn, the C# ones with the JIT and as Native AOT. All of
# them have to get the same, also from what they wrote. The C# ones write with the usual escapes and with UseRelaxedEscaping, which
# leaves text outside ASCII as it is, like simdjson. Needs curl and a C++ compiler: g++, clang++ without it, or the one in CXX.
# ROUNDS says how often, SIMDJSON where simdjson.h, simdjson.cpp and twitter.json are, if they are there already.
set -euo pipefail
here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)/Odinson.SimdjsonBenchmarks"
version=v5.6.1
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT

files="${SIMDJSON:-$work}"
if [[ -z "${SIMDJSON:-}" ]]; then
  for file in singleheader/simdjson.h singleheader/simdjson.cpp jsonexamples/twitter.json; do
    curl -fsSL "https://raw.githubusercontent.com/simdjson/simdjson/$version/$file" -o "$work/$(basename "$file")"
  done

  # Nothing is compiled or read that isn't what this version had when the script was written.
  hash=(sha256sum)
  command -v sha256sum > /dev/null || hash=(shasum -a 256)
  (cd "$work" && "${hash[@]}" -c - >&2) <<'HASHES'
25a27e4e56907ce7a2dc13ad2a8d63a0bf25f2c45b863d570df7d2316de44e19  simdjson.h
0f45413c427dea646e85b4bf51e57afd21d076a1549f3fda016565e2e3b9c528  simdjson.cpp
30721e496a8d73cfc50658923c34eb2c0fbe15ee6835005e43ee624d8dedf200  twitter.json
HASHES
fi

# On x64 all of them for processors with AVX2. Native AOT leaves it out otherwise, and simdjson's on-demand mode too.
processor=native
options=(${PUBLISH_OPTIONS:-})
if [[ "$(uname -m)" == x86_64 ]]; then
  processor=x86-64-v3
  options+=(-p:IlcInstructionSet=x86-64-v3)
fi

compiler="${CXX:-$(command -v g++ || command -v clang++)}"
"$compiler" -std=c++20 -O3 -march="$processor" -DNDEBUG -I "$files" "$here/simdjson.cpp" "$files/simdjson.cpp" -o "$work/simdjson"
for escaping in Usual Relaxed; do
  dotnet publish "$here" -c Release -o "$work/aot-$escaping" --use-current-runtime -p:Escaping="$escaping" -v q -nologo "${options[@]}" >&2
  dotnet build "$here" -c Release -o "$work/jit-$escaping" -p:PublishAot=false -p:Escaping="$escaping" -v q -nologo >&2
done

for ((round = 0; round < ${ROUNDS:-6}; round++)); do
  "$work/simdjson" checked "$files/twitter.json"
  "$work/simdjson" on-demand "$files/twitter.json"
  "$work/simdjson" write "$files/twitter.json"
  for run in 'Usual read' 'Usual write' 'Relaxed write'; do
    read -r escaping operation <<< "$run"
    for library in Odinson SystemTextJson; do
      echo "JIT: $(dotnet "$work/jit-$escaping/Odinson.SimdjsonBenchmarks.dll" "$library" "$operation" "$files/twitter.json")"
      echo "Native AOT: $("$work/aot-$escaping/Odinson.SimdjsonBenchmarks" "$library" "$operation" "$files/twitter.json")"
    done
  done
done | tee "$work/times"

if [[ "$(sed 's/.*sum //' "$work/times" | sort -u | wc -l)" != 1 ]]; then
  echo 'They did not read the same.' >&2
  exit 1
fi
