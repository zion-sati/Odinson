#!/usr/bin/env bash
# How many requests an ASP.NET Core server answers a second with System.Text.Json and with Odinson, and how much processor time
# it takes for each. It is the JSON test of HTTP Arena (https://github.com/http-arena/HttpArena), with its data. The server
# gets one half of the processor's cores and wrk, which sends the requests, the other. Needs Linux, curl, taskset and wrk
# (https://github.com/wg/wrk). ROUNDS says how often, WRK where wrk is, if it isn't on the path.
set -euo pipefail
here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
wrk="${WRK:-wrk}"
command -v "$wrk" > /dev/null || { echo 'wrk is missing: https://github.com/wg/wrk' >&2; exit 1; }
work="$(mktemp -d)"
server=''
trap 'if [[ -n "$server" ]]; then kill "$server" 2> /dev/null || true; fi; rm -rf "$work"' EXIT

curl -fsSL https://raw.githubusercontent.com/http-arena/HttpArena/0e414162bf3e03f26460aaf62b9efcf63a28ccd2/data/dataset.json -o "$work/dataset.json"
(cd "$work" && sha256sum -c - >&2 <<< '210c0a3cfc79337861239410dcc5fece53264f068e8dafa88e6b9029edd87559  dataset.json')
dotnet publish "$here/Odinson.WebBenchmarks" -c Release -o "$work/server" -v q -nologo >&2

cores=$(nproc)
half=$((cores / 2))
ticks=$(getconf CLK_TCK)

start() {
  taskset -c "0-$((half - 1))" "$work/server/Odinson.WebBenchmarks" "$work/dataset.json" > /dev/null &
  server=$!
  until curl -fs -o /dev/null http://localhost:5080/text; do
    kill -0 "$server" || exit 1
    sleep 0.2
  done
}

stop() {
  kill "$server"
  wait "$server" || true
  server=''
}

load() { # seconds address
  taskset -c "$half-$((cores - 1))" "$wrk" "-t$((cores - half))" -c64 "-d$1s" "$2"
}

spent() {
  awk '{ print $14 + $15 }' "/proc/$server/stat"
}

measure() { # name address
  local before after
  start
  load 12 "$2" > /dev/null
  before=$(spent)
  load 15 "$2" > "$work/result"
  after=$(spent)
  stop
  if grep -q 'Non-2xx\|Socket errors' "$work/result"; then cat "$work/result" >&2; exit 1; fi
  awk -v name="$1" -v spent="$((after - before))" -v ticks="$ticks" '
    /requests in/ { requests = $1 }
    /Requests\/sec/ { printf "%-34s %9.0f requests/s %7.1f us of processor time each\n", name, $2, spent / ticks * 1e6 / requests }
  ' "$work/result"
}

start
for library in stj odinson; do curl -fs "http://localhost:5080/$library/50?m=3" -o "$work/$library.json"; done
stop
cmp "$work/stj.json" "$work/odinson.json"
echo "Both answer with the same $(wc -c < "$work/stj.json") bytes for 50 items."

for ((round = 0; round < ${ROUNDS:-5}; round++)); do
  for count in 50 5; do
    measure "System.Text.Json, $count items" "http://localhost:5080/stj/$count?m=3"
    measure "Odinson, $count items" "http://localhost:5080/odinson/$count?m=3"
  done
done
measure 'No JSON' http://localhost:5080/text
