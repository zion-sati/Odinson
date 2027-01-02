#!/usr/bin/env bash
# Downloads the files that compare-with-rust.sh and compare-with-simdjson.sh read into the folder that is given, and checks
# that they are what they were when the scripts were written.
set -euo pipefail
work="$1"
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
