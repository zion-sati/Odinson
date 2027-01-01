#!/usr/bin/env bash
# Publishes the benchmarks as Native AOT, counts the instructions of each operation with Linux perf, and prints its best
# time. Unlike time, the count hardly depends on what else the machine does.
#   -p:Types=Classes                as an argument: with plain classes instead of positional records
#   EVENT=cpu_core/instructions/u   on processors with two kinds of cores, together with taskset -c <fast cores>
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/Odinson.NativeBenchmarks"
rounds=5
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
dotnet publish -c Release -o "$work/program" -v q -nologo --use-current-runtime "$@" >&2
export PERF_COMMANDS="$work/commands" PERF_ANSWERS="$work/answers"
mkfifo "$PERF_COMMANDS" "$PERF_ANSWERS"

for operation in ReadEvent:1000000 WriteEvent:1000000 ReadOrder:20000 WriteOrder:20000 \
    ReadAccount:1000 ReadAccountInOtherOrder:1000 WriteAccount:1000 ReadDiscussion:2000 WriteDiscussion:2000 \
    ReadChain:10000 WriteChain:10000 ReadTree:100 WriteTree:100 WriteDepartments:2000 \
    ReadMessages:500 WriteMessages:500 ReadCurrencies:200 WriteCurrencies:200 ReadCountries:200 WriteCountries:200 \
    ReadCatalog:20 WriteCatalog:20; do
  for library in SystemTextJson Odinson; do
    name="${operation%%:*}$library" times="${operation##*:}"
    printed=$(perf stat -x, -e "${EVENT:-instructions:u}" -D -1 --control "fifo:$PERF_COMMANDS,$PERF_ANSWERS" \
      -o "$work/result" "$work/program/Odinson.NativeBenchmarks" "$name" "$times" 2> /dev/null | grep "^$name ")
    awk -F, -v name="$name" -v runs=$((times * rounds)) -v time="${printed#* }" \
      '$1 ~ /^[0-9]+$/ { sum += $1 } END { printf "%-38s %12d instructions   %s\n", name, sum / runs, time }' "$work/result"
  done
done
