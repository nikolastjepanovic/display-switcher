<#
.SYNOPSIS
    Builds Display Switcher release artifacts locally, the same way the release workflow does.

.DESCRIPTION
    For every runtime (win-x64, win-arm64):
      1. dotnet publish  -> self-contained DisplaySwitcher.exe (no .NET install needed). The few native
                            WPF DLLs stay next to the exe instead of being extracted to %TEMP% at runtime,
                            so the app never leaves files behind on the PC. The exe is NOT compressed:
                            a compressed single-file app unpacks the whole runtime into RAM on every start
                            (about 130 MB more memory). The ZIP and the installer are compressed instead.
      2. portable ZIP    -> DisplaySwitcher-<ver>-win-<arch>-portable.zip (a "DisplaySwitcher" folder)
      3. installer       -> DisplaySwitcher-<ver>-win-<arch>-setup.exe (only if Inno Setup 6 is installed)
    Then writes SHA256SUMS.txt for everything in artifacts/release.

.EXAMPLE
    ./build/build.ps1
    ./build/build.ps1 -Version 0.2.0 -Runtimes win-x64 -SkipTests
#>
[CmdletBinding()]
param(
    [string]$Version,
    [string[]]$Runtimes = @('win-x64', 'win-arm64'),
    [string]$Configuration = 'Release',
    [switch]$SkipTests,
    [switch]$SkipInstaller
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$artifacts = Join-Path $root 'artifacts'
$publishRoot = Join-Path $artifacts 'publish'
$releaseDir = Join-Path $artifacts 'release'
$appProject = Join-Path $root 'src/DisplaySwitcher.App/DisplaySwitcher.App.csproj'

if (-not $Version) {
    [xml]$props = Get-Content (Join-Path $root 'Directory.Build.props')
    $Version = ($props.Project.PropertyGroup | Where-Object { $_.Version } | Select-Object -First 1).Version
}
Write-Host "Display Switcher $Version" -ForegroundColor Cyan

$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'

if (Test-Path $artifacts) { Remove-Item $artifacts -Recurse -Force }
New-Item -ItemType Directory -Force -Path $publishRoot, $releaseDir | Out-Null

if (-not $SkipTests) {
    Write-Host "`n== Tests" -ForegroundColor Cyan
    dotnet test (Join-Path $root 'DisplaySwitcher.sln') -c $Configuration -p:Version=$Version
    if ($LASTEXITCODE -ne 0) { throw 'Tests failed.' }
}

$iscc = @(
    (Get-Command iscc.exe -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Source),
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
    "$env:ProgramFiles\Inno Setup 6\ISCC.exe",
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
) | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1

foreach ($rid in $Runtimes) {
    $arch = $rid -replace '^win-', ''
    $out = Join-Path $publishRoot $rid
    Write-Host "`n== Publish $rid" -ForegroundColor Cyan
    dotnet publish $appProject -c $Configuration -r $rid --self-contained true `
        -p:Version=$Version `
        -p:PublishSingleFile=true `
        -p:EnableCompressionInSingleFile=false `
        -p:DebugType=embedded `
        -o $out
    if ($LASTEXITCODE -ne 0) { throw "Publish failed for $rid." }

    # Portable ZIP: everything in one "DisplaySwitcher" folder plus a marker that keeps settings next to the exe.
    $staging = Join-Path $artifacts "portable-$rid\DisplaySwitcher"
    New-Item -ItemType Directory -Force -Path $staging | Out-Null
    Copy-Item (Join-Path $out '*') $staging -Recurse
    Copy-Item (Join-Path $root 'LICENSE') (Join-Path $staging 'LICENSE.txt')
    @"
Display Switcher $Version (portable, $arch)

This file turns on portable mode: settings, profiles and logs are stored in the
"data" folder next to DisplaySwitcher.exe instead of your user profile.
Delete this file to use the normal per-user location instead.

To remove Display Switcher completely: turn off "Start with Windows" in Settings
(if you turned it on), exit the app from the tray, then delete this folder.
Nothing else is left on your PC.

Documentation: https://github.com/nikolastjepanovic/display-switcher
"@ | Set-Content -Encoding UTF8 (Join-Path $staging 'portable.txt')
    $zip = Join-Path $releaseDir "DisplaySwitcher-$Version-$rid-portable.zip"
    Compress-Archive -Path $staging -DestinationPath $zip -CompressionLevel Optimal
    Write-Host "  -> $zip"

    if (-not $SkipInstaller) {
        if ($iscc) {
            Write-Host "== Installer $rid" -ForegroundColor Cyan
            & $iscc "/DAppVersion=$Version" "/DArch=$arch" "/DSourceDir=$out" "/O$releaseDir" (Join-Path $root 'installer/DisplaySwitcher.iss') | Out-Host
            if ($LASTEXITCODE -ne 0) { throw "Installer build failed for $rid." }
        }
        else {
            Write-Warning 'Inno Setup 6 (ISCC.exe) not found - skipping the installer. The release workflow builds it on GitHub.'
        }
    }
}

Write-Host "`n== Checksums" -ForegroundColor Cyan
$sums = Get-ChildItem $releaseDir -File | Where-Object Name -ne 'SHA256SUMS.txt' | Sort-Object Name | ForEach-Object {
    $hash = (Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    "$hash  $($_.Name)"
}
$sums | Set-Content -Encoding ascii (Join-Path $releaseDir 'SHA256SUMS.txt')
$sums | ForEach-Object { Write-Host "  $_" }

Write-Host "`nDone. Artifacts: $releaseDir" -ForegroundColor Green
