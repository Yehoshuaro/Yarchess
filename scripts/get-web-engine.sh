#!/usr/bin/env bash
# Puts Stockfish 19 lite (WASM, single-threaded, GPLv3) into src/Yarchess.Web/wwwroot/stockfish. Not committed.
set -euo pipefail
root="$(cd "$(dirname "$0")/.." && pwd)"; dest="$root/src/Yarchess.Web/wwwroot/stockfish"; tmp="$(mktemp -d)"
curl -fsSL https://registry.npmjs.org/stockfish/-/stockfish-19.0.2.tgz -o "$tmp/sf.tgz"
tar -xzf "$tmp/sf.tgz" -C "$tmp"
mkdir -p "$dest"
cp "$tmp/package/bin/stockfish-19-lite-single.js" "$tmp/package/bin/stockfish-19-lite-single.wasm" "$tmp/package/Copying.txt" "$dest/" 2>/dev/null \
  || cp "$tmp/package/bin/stockfish-19-lite-single."{js,wasm} "$dest/"
ls -la "$dest"
