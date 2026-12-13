#!/usr/bin/env bash
# Downloads Stockfish 17.1 (GPLv3) into tools/stockfish. Binary is NOT committed.
set -euo pipefail
root="$(cd "$(dirname "$0")/.." && pwd)"; dest="$root/tools/stockfish"; mkdir -p "$dest"
case "$(uname -s)-$(uname -m)" in
  Darwin-arm64) asset=stockfish-macos-m1-apple-silicon.tar ;;
  Darwin-*)     asset=stockfish-macos-x86-64-avx2.tar ;;
  *)            asset=stockfish-ubuntu-x86-64-avx2.tar ;;
esac
curl -fL "https://github.com/official-stockfish/Stockfish/releases/download/sf_17.1/$asset" -o /tmp/sf.tar
tar -xf /tmp/sf.tar -C "$dest" --strip-components=1
chmod +x "$dest"/stockfish*
ls "$dest"/stockfish-*
