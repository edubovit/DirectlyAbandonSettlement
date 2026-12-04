@echo off
setlocal

REM ================================
REM Config
REM ================================
set "CURRENTVER=1.7"
set "VERSION_FOLDERS=1.0 1.1 1.2 1.3 1.4 1.5 1.6 %CURRENTVER%"
REM Determine build configuration from arg/env/MSBuild (default: Release)
set "_CONFIG_ARG=%~1"
if defined _CONFIG_ARG (
    set "CONFIG=%_CONFIG_ARG%"
) else if defined Configuration (
    REM Provided by MSBuild/VS (e.g., Debug/Release)
    set "CONFIG=%Configuration%"
) else if defined ConfigurationName (
    REM Alternate MSBuild var
    set "CONFIG=%ConfigurationName%"
) else if not defined CONFIG (
    set "CONFIG=Release"
)
set "_CONFIG_ARG="

REM Check for --no-version flag to skip version increment (for local testing)
set "SKIP_VERSION="
if "%~2"=="--no-version" set "SKIP_VERSION=1"
if "%~2"=="--noversion" set "SKIP_VERSION=1"
if "%~2"=="/noversion" set "SKIP_VERSION=1"

REM Hardcoded fallback (your known-good location)
set "FALLBACK_MODS=F:\SteamLibrary\steamapps\common\RimWorld\Mods"

REM ================================
REM RimWorld Mods path auto-detect (multi-library aware, brace-safe)
REM ================================
set "MODS_PATH="
set "TMPPS=%TEMP%\rw_findmods_%RANDOM%.ps1"

REM Build a small PowerShell script that prints the Mods path and exits
> "%TMPPS%" echo $steam = (Get-ItemProperty -Path HKCU:\Software\Valve\Steam -Name SteamPath -ErrorAction SilentlyContinue).SteamPath
>>"%TMPPS%" echo if ($steam) {
>>"%TMPPS%" echo ^    $paths = @($steam)
>>"%TMPPS%" echo ^    $default = Join-Path $steam 'steamapps\common\RimWorld\Mods'
>>"%TMPPS%" echo ^    if (Test-Path $default) { $default; exit }
>>"%TMPPS%" echo ^    $vdf = Join-Path $steam 'steamapps\libraryfolders.vdf'
>>"%TMPPS%" echo ^    if (Test-Path $vdf) {
>>"%TMPPS%" echo ^        $txt = Get-Content -Raw $vdf
>>"%TMPPS%" echo ^        foreach ($line in $txt -split "`n") {
>>"%TMPPS%" echo ^            if ($line -match '"path"\s+"([^"]+)"') { $paths += $Matches[1] }
>>"%TMPPS%" echo ^        }
>>"%TMPPS%" echo ^    }
>>"%TMPPS%" echo ^    foreach ($p in $paths) {
>>"%TMPPS%" echo ^        $mods = Join-Path $p 'steamapps\common\RimWorld\Mods'
>>"%TMPPS%" echo ^        if (Test-Path $mods) { $mods; exit }
>>"%TMPPS%" echo ^    }
>>"%TMPPS%" echo }

for /f "usebackq delims=" %%P in (`powershell -NoLogo -NoProfile -ExecutionPolicy Bypass -File "%TMPPS%"`) do (
    set "MODS_PATH=%%P"
)

del /q "%TMPPS%" >nul 2>&1

if not defined MODS_PATH (
    set "MODS_PATH=%FALLBACK_MODS%"
)

echo RimWorld Mods path is: "%MODS_PATH%"

REM ================================
REM Read mod name from About/About.xml
REM ================================
set "MODNAME="
for /f "delims=" %%a in ('powershell -NoLogo -NoProfile -Command ^
  "[xml]$about=Get-Content '.\About\About.xml'; $about.ModMetaData.name"') do (
    set "MODNAME=%%a"
)
if not defined MODNAME (
    echo Failed to read mod name from About\About.xml. Aborting.
    exit /b 1
)
echo Mod name is: %MODNAME%

REM Destination root = Mods\<ModName>\
for %%D in ("%MODS_PATH%") do set "MODS_PATH=%%~fD"
for %%D in ("..") do set "PROJECT_PARENT=%%~fD"
set "MODROOT=%MODS_PATH%\%MODNAME%"

REM ================================
REM Version Management
REM ================================
if defined SKIP_VERSION (
    echo Skipping version increment [--no-version flag set]
    if exist "Source\VersionInfo.cs" (
        echo Using existing version info...
    ) else (
        echo WARNING: VersionInfo.cs does not exist. Generating without increment...
        powershell -NoProfile -ExecutionPolicy Bypass -File ".vscode\update-version.ps1" -Config "%CONFIG%" -SkipIncrement
    )
) else (
    echo Updating version...
    powershell -NoProfile -ExecutionPolicy Bypass -File ".vscode\update-version.ps1" -Config "%CONFIG%"
    if errorlevel 1 (
        echo Version update failed. Aborting.
        exit /b 1
    )
)

REM ================================
REM Build
REM ================================
echo Building %MODNAME% with configuration: %CONFIG% ...
dotnet build ".vscode\DirectAbandonSet.csproj" -c "%CONFIG%"
if errorlevel 1 (
    echo Build failed. Aborting.
    exit /b %errorlevel%
)

setlocal EnableExtensions EnableDelayedExpansion

REM ================================
REM Package just the runtime folders from the checkout
REM ================================
set "ZIPCONTENTS=About LoadFolders.xml"
for %%D in (%VERSION_FOLDERS% Assemblies Languages Textures Defs Patches) do if exist "%%D\" (
    set "ZIPCONTENTS=!ZIPCONTENTS! %%D"
)
set "ZIPDEST=!CD!\!MODNAME!_!CURRENTVER!-!CONFIG!.zip"
echo Creating ZIP archive (tar)...
tar.exe -a -cf "!ZIPDEST!" --exclude "%CURRENTVER%/Patches/_removed/*.xml" !ZIPCONTENTS! || exit /b 1
echo ZIP created at: "!ZIPDEST!"

REM A checkout directly under Mods is already installed, regardless of its name.
if /i not "!MODS_PATH!"=="!PROJECT_PARENT!" (
    if not exist "!MODROOT!\" mkdir "!MODROOT!" || exit /b 1
    for %%V in (%VERSION_FOLDERS%) do if exist "%%V\" if exist "!MODROOT!\%%V\" (
        rmdir /s /q "!MODROOT!\%%V" || exit /b 1
    )
    tar.exe -xf "!ZIPDEST!" -C "!MODROOT!" || exit /b 1
)

echo Done.
endlocal
