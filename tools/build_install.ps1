# Build the DLL, export the PCK and copy both (plus the manifest) into the game's mods folder.
# Usage: pwsh tools/build_install.ps1 [-NoInstall]
param([switch]$NoInstall)
$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
$godot = 'C:\megadot\Godot_v4.5.1-stable_mono_win64\Godot_v4.5.1-stable_mono_win64_console.exe'
$mods = 'Y:\SteamLibrary\steamapps\common\Slay the Spire 2\mods\SuperAxebot'
$scratch = Join-Path $repo 'dist\_build_copy\'

# The template copies the DLL into the game on every build; send that copy to dist instead and install below.
dotnet build "$repo\SuperAxebot.csproj" -c Release "-p:ModsPath=$scratch"
if ($LASTEXITCODE -ne 0) { throw 'dotnet build failed' }

New-Item -ItemType Directory -Force -Path "$repo\dist" | Out-Null
& $godot --headless --path $repo --import | Out-Null
& $godot --headless --path $repo --export-pack BasicExport "$repo\dist\SuperAxebot.pck"
if (-not (Test-Path "$repo\dist\SuperAxebot.pck")) { throw 'PCK export failed' }

if (-not $NoInstall) {
    New-Item -ItemType Directory -Force -Path $mods | Out-Null
    Copy-Item "$repo\.godot\mono\temp\bin\Release\SuperAxebot.dll" $mods -Force
    Copy-Item "$repo\SuperAxebot.json" $mods -Force
    Copy-Item "$repo\dist\SuperAxebot.pck" $mods -Force
    Write-Host "Installed to $mods"
}
