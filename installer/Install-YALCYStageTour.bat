@echo off
rem YALCY Stage Tour Link installer. Put this file in the Stage Tour game folder (next to StageTour.exe) and run it.
rem It installs MelonLoader if needed, then the mod. Run it again to update or remove them.
setlocal
set "YST_DIR=%~dp0"
set "YST_SELF=%~f0"
powershell -NoProfile -ExecutionPolicy Bypass -Command "$s = [IO.File]::ReadAllText($env:YST_SELF); $i = $s.IndexOf([string][char]10 + '#PS' + 'SCRIPT'); & ([ScriptBlock]::Create($s.Substring($i + 1)))"
echo.
pause
exit /b

#PSSCRIPT
$ErrorActionPreference = 'Stop'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

$game = $env:YST_DIR.TrimEnd('\')
$melonVersion = 'v0.7.3'
$melonUrl = "https://github.com/LavaGang/MelonLoader/releases/download/$melonVersion/MelonLoader.x64.zip"
$melonHash = '5B2B2F3D1CD42B59EC886C5BDC2663EDAE87A0097A4F4A8F58C0965A99DDA416'
$modUrl = 'https://github.com/swiiftex/YALCYStageTourLink/releases/latest/download/YALCYStageTour.dll'
if ($env:YST_MELON_URL) { $melonUrl = $env:YST_MELON_URL } # for testing the installer offline
$mods = Join-Path $game 'Mods'
$modDll = Join-Path $mods 'YALCYStageTour.dll'

function Stop-Install([string]$message) {
    Write-Host ''
    Write-Host $message -ForegroundColor Red
    exit 1
}

function Remove-IfThere([string]$path) {
    if (Test-Path -LiteralPath $path) { Remove-Item -LiteralPath $path -Recurse -Force }
}

try {
    Write-Host 'YALCY Stage Tour Link installer' -ForegroundColor Cyan
    Write-Host ''
    if (-not (Test-Path -LiteralPath (Join-Path $game 'StageTour.exe'))) {
        Stop-Install "StageTour.exe is not in $game.`nPut this file in the Stage Tour game folder (in Steam: right-click Stage Tour > Manage > Browse local files) and run it from there."
    }
    if (Get-Process StageTour -ErrorAction SilentlyContinue) { Stop-Install 'Close Stage Tour first, then run this again.' }

    $action = 'install'
    if (Test-Path -LiteralPath $modDll) {
        Write-Host 'The mod is already installed.'
        Write-Host '  U  Update or reinstall it'
        Write-Host '  R  Remove the mod'
        Write-Host '  F  Remove the mod and MelonLoader'
        Write-Host '  Q  Quit'
        switch ((Read-Host 'Choose').Trim().ToUpperInvariant()) {
            'U' { }
            'R' { $action = 'remove' }
            'F' { $action = 'full' }
            default { exit 0 }
        }
    }

    if ($action -ne 'install') {
        Remove-IfThere $modDll
        Remove-IfThere (Join-Path $game 'UserData\YALCYStageTour')
        Write-Host 'Removed the mod and its settings.'
        if ($action -eq 'full') {
            $others = @(Get-ChildItem -LiteralPath $mods, (Join-Path $game 'Plugins') -Filter *.dll -ErrorAction SilentlyContinue)
            if ($others.Count -gt 0) {
                Write-Host "MelonLoader was kept because other mods still use it: $(($others | ForEach-Object Name) -join ', ')"
            }
            else {
                foreach ($item in 'version.dll', 'MelonLoader', 'Mods', 'Plugins', 'UserData', 'UserLibs') { Remove-IfThere (Join-Path $game $item) }
                Write-Host 'Removed MelonLoader. The game folder is back to how Steam installed it.'
            }
        }
        exit 0
    }

    if ((Test-Path -LiteralPath (Join-Path $game 'version.dll')) -and (Test-Path -LiteralPath (Join-Path $game 'MelonLoader\net6\MelonLoader.dll'))) {
        Write-Host 'MelonLoader is already installed.'
    }
    else {
        Write-Host "Downloading MelonLoader $melonVersion from github.com/LavaGang/MelonLoader..."
        $zip = Join-Path ([IO.Path]::GetTempPath()) "MelonLoader.x64.$melonVersion.zip"
        Invoke-WebRequest -Uri $melonUrl -OutFile $zip -UseBasicParsing
        if ((Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash -ne $melonHash) {
            Remove-Item -LiteralPath $zip -Force
            Stop-Install 'The MelonLoader download was not the expected file, so nothing was installed.'
        }
        Expand-Archive -LiteralPath $zip -DestinationPath $game -Force
        Remove-Item -LiteralPath $zip -Force
        Write-Host 'Installed MelonLoader.'
    }

    New-Item -ItemType Directory -Force $mods | Out-Null
    $bundled = Join-Path (Split-Path -Parent $env:YST_SELF) 'YALCYStageTour.dll'
    if (Test-Path -LiteralPath $bundled) {
        Move-Item -LiteralPath $bundled -Destination $modDll -Force
    }
    else {
        Write-Host 'Downloading the latest YALCY Stage Tour Link...'
        Invoke-WebRequest -Uri $modUrl -OutFile $modDll -UseBasicParsing
    }
    Write-Host 'Installed the mod.' -ForegroundColor Green

    Write-Host ''
    Write-Host 'Next:'
    Write-Host '  1. Open YALCY. The mod sends to its YARG input on UDP port 36107.'
    Write-Host '  2. Start Stage Tour. The first start with MelonLoader takes a minute or two while it prepares the game.'
    Write-Host '  3. Play in offline modes only: using mods online may break the game''s terms.'
    Write-Host ''
    Write-Host 'Settings: UserData\MelonPreferences.cfg, section [YALCYStageTour] (YALCY''s address and port).'
    Write-Host 'Cue choices: UserData\YALCYStageTour\cues.txt (made the first time the game starts with the mod).'
    Write-Host 'Run this file again to update or remove the mod.'
}
catch [UnauthorizedAccessException] {
    Stop-Install "Windows would not let this write to the game folder. Right-click the file and choose Run as administrator.`n$($_.Exception.Message)"
}
catch {
    Stop-Install "Something went wrong: $($_.Exception.Message)"
}
