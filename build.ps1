# Builds the mod against your Stage Tour install, runs the tests, and packages a release into dist\.
#
# Needs MelonLoader in the game folder, and the game started once with it so that MelonLoader\Il2CppAssemblies exists.
# Rebuild after a Stage Tour update (start the game once first so those are regenerated).
#
#   .\build.ps1
#   .\build.ps1 -Game "D:\SteamLibrary\steamapps\common\STAGE TOUR" -Install
param(
    [string]$Game = "C:\Program Files (x86)\Steam\steamapps\common\STAGE TOUR",
    [switch]$Install
)
$ErrorActionPreference = "Stop"
$root = $PSScriptRoot

if (-not (Test-Path (Join-Path $Game "MelonLoader\Il2CppAssemblies"))) {
    throw "No MelonLoader\Il2CppAssemblies in $Game. Install MelonLoader and start the game once first."
}

dotnet test (Join-Path $root "tests\YALCYStageTour.Tests\YALCYStageTour.Tests.csproj") -c Release
if ($LASTEXITCODE -ne 0) { throw "tests failed" }
dotnet build (Join-Path $root "src\YALCYStageTour\YALCYStageTour.csproj") -c Release "-p:GameDir=$Game"
if ($LASTEXITCODE -ne 0) { throw "build failed" }

$dll = Join-Path $root "src\YALCYStageTour\bin\Release\net6.0\YALCYStageTour.dll"
$version = [regex]::Match((Get-Content (Join-Path $root "src\YALCYStageTour\StageTourLink.cs") -Raw), 'MelonInfo\([^,]+,\s*"[^"]+",\s*"([^"]+)"').Groups[1].Value
$dist = Join-Path $root "dist"
$stage = Join-Path $dist "YALCYStageTourLink"
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
New-Item -ItemType Directory -Force $stage | Out-Null
Copy-Item $dll, (Join-Path $root "installer\Install-YALCYStageTour.bat") $stage
$zip = Join-Path $dist "YALCYStageTourLink-v$version.zip"
if (Test-Path $zip) { Remove-Item $zip -Force }
Compress-Archive -Path (Join-Path $stage "*") -DestinationPath $zip
Write-Host "Packaged $zip"

if ($Install) {
    if (Get-Process StageTour -ErrorAction SilentlyContinue) { throw "Close Stage Tour before installing." }
    New-Item -ItemType Directory -Force (Join-Path $Game "Mods") | Out-Null
    Copy-Item $dll (Join-Path $Game "Mods") -Force
    Write-Host "Installed into $Game\Mods"
}
