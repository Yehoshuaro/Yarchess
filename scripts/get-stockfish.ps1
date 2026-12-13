# Downloads Stockfish 17.1 (GPLv3) into tools/stockfish. Binary is NOT committed.
$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot -Parent
$dest = Join-Path $root "tools\stockfish"
New-Item -ItemType Directory -Force $dest | Out-Null
$url = "https://github.com/official-stockfish/Stockfish/releases/download/sf_17.1/stockfish-windows-x86-64-avx2.zip"
$zip = Join-Path $env:TEMP "stockfish.zip"
Invoke-WebRequest $url -OutFile $zip
Expand-Archive $zip -DestinationPath $dest -Force
Get-ChildItem $dest -Recurse -Filter "stockfish*.exe" | Select-Object -First 1 | ForEach-Object { "Stockfish: $($_.FullName)" }
# Old CPU without AVX2? Replace avx2 with sse41-popcnt in the URL.
