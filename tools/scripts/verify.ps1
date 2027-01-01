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

Write-Host "==> 1/6 Checking Godot version ($godotExe)"
& $godotExe --version
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

$debugBuildArgs = @("build", $solutionPath, "-c", "Debug", "--nologo")
$releaseBuildArgs = @("build", $solutionPath, "-c", "Release", "--nologo")
if ($NoRestore) {
    $debugBuildArgs += "--no-restore"
    $releaseBuildArgs += "--no-restore"
}

Write-Host "==> 2/6 Building HolyFpv.sln (Debug)"
& dotnet @debugBuildArgs
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "==> 3/6 Building HolyFpv.sln (Release)"
& dotnet @releaseBuildArgs
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "==> 4/6 Running xUnit tests (HolyFpv.Core.Tests)"
& dotnet test $solutionPath -c Debug --no-build --nologo --verbosity normal
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "==> 5/6 Running Godot headless MapClearanceVerify.tscn"
& $godotExe --headless --path $godotProjectDir res://Scenes/Tests/MapClearanceVerify.tscn
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "==> 6/6 Running Godot headless HeadlessSimTest.tscn"
& $godotExe --headless --path $godotProjectDir res://Scenes/Tests/HeadlessSimTest.tscn
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "==> All HOLY FPV verification checks passed."
