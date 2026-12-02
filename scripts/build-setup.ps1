<#
.SYNOPSIS
    Builds dist\PlainStart-Setup.exe: one self-contained file (includes .NET) that installs
    PlainStart for the current user when double-clicked. Keep it with your backups so a fresh
    Windows needs nothing else.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File scripts\build-setup.ps1
#>
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'

$repo    = Split-Path -Parent $PSScriptRoot
$project = Join-Path $repo 'src\PlainStart\PlainStart.csproj'
$dist    = Join-Path $repo 'dist'
$publish = Join-Path $dist 'publish'

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw "Building needs the .NET 10 SDK:  winget install Microsoft.DotNet.SDK.10"
}

if (Test-Path $publish) { Remove-Item $publish -Recurse -Force }
Write-Host "Building a self-contained single-file PlainStart..."
& dotnet publish $project -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true -p:DebugType=none `
    -o $publish --nologo -v quiet
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed (exit code $LASTEXITCODE)." }

$setup = Join-Path $dist 'PlainStart-Setup.exe'
Copy-Item (Join-Path $publish 'PlainStart.exe') $setup -Force
Remove-Item $publish -Recurse -Force

$size = [math]::Round((Get-Item $setup).Length / 1MB, 1)
Write-Host ""
Write-Host "Done: $setup ($size MB)"
Write-Host "Double-click it on any Windows 11 PC to install PlainStart for that user (no admin, no .NET needed)."
