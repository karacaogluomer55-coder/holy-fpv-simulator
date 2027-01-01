[CmdletBinding()]
param(
    [switch]$NoRestore
)

$ErrorActionPreference = "Stop"

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path
$solutionPath = Join-Path $repoRoot "HolyFpv.sln"
$godotDir = Join-Path $repoRoot "tools\godot"
$godotProjectDir = Join-Path $repoRoot "godot"

$godotExe = Get-ChildItem -Path $godotDir -Recurse -Filter "*_console.exe" -ErrorAction SilentlyContinue |
    Select-Object -First 1 -ExpandProperty FullName

if (-not $godotExe) {
    Write-Error "Portable Godot 4 .NET console executable not found under '$godotDir'."
    exit 1
}

$env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"

Write-Host "==> Checking Godot version ($godotExe)"
& $godotExe --version
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

$buildArgs = @("build", $solutionPath, "--nologo")
if ($NoRestore) { $buildArgs += "--no-restore" }

Write-Host "==> Building HolyFpv.sln"
& dotnet @buildArgs
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "==> Running xUnit tests"
& dotnet test $solutionPath --no-build --nologo --verbosity normal
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "==> Running Godot headless boot check"
& $godotExe --headless --path $godotProjectDir --quit
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "==> All HOLY FPV verification checks passed."
