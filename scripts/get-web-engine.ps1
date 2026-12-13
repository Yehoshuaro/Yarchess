# Puts Stockfish 19 lite (WASM, single-threaded, GPLv3) into src\Yarchess.Web\wwwroot\stockfish. Not committed.
$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot -Parent
$dest = Join-Path $root "src\Yarchess.Web\wwwroot\stockfish"
$tmp = Join-Path $env:TEMP "yarchess-sf"
New-Item -ItemType Directory -Force $tmp, $dest | Out-Null
Invoke-WebRequest "https://registry.npmjs.org/stockfish/-/stockfish-19.0.2.tgz" -OutFile "$tmp\sf.tgz"
tar -xzf "$tmp\sf.tgz" -C $tmp
Copy-Item "$tmp\package\bin\stockfish-19-lite-single.js", "$tmp\package\bin\stockfish-19-lite-single.wasm" $dest -Force
Get-ChildItem $dest | Format-Table Name, Length
