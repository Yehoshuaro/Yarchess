# Local run of the site: http://localhost:5000
$root = Split-Path $PSScriptRoot -Parent
if (-not (dotnet workload list | Select-String "wasm-tools")) { dotnet workload install wasm-tools }
if (-not (Test-Path "$root\src\Yarchess.Web\wwwroot\stockfish\stockfish-19-lite-single.wasm")) { & "$PSScriptRoot\get-web-engine.ps1" }
dotnet run --project "$root\src\Yarchess.Web" -c Release --urls http://localhost:5000
