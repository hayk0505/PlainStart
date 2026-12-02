<#
.SYNOPSIS
    Builds PlainStart from this folder and installs it for the current user.

.DESCRIPTION
    - Needs the .NET 10 SDK (winget install Microsoft.DotNet.SDK.10).
    - Installs to %LOCALAPPDATA%\Programs\PlainStart. No admin rights, no service, no driver.
    - Adds HKCU\...\Run\PlainStart so it starts when you sign in (skip with -NoAutostart).
    - Starts PlainStart in the background.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File scripts\install.ps1
#>
[CmdletBinding()]
param(
    [switch]$NoAutostart
)

$ErrorActionPreference = 'Stop'

$repo       = Split-Path -Parent $PSScriptRoot
$project    = Join-Path $repo 'src\PlainStart\PlainStart.csproj'
$installDir = Join-Path $env:LOCALAPPDATA 'Programs\PlainStart'
$exe        = Join-Path $installDir 'PlainStart.exe'
$runKey     = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'

function Stop-PlainStart {
    $running = @(Get-Process -Name PlainStart -ErrorAction SilentlyContinue)
    if ($running.Count -eq 0) { return }
    Write-Host "Stopping the running PlainStart..."
    foreach ($p in $running) {
        try { if ($p.Path) { & $p.Path --quit } } catch { }
    }
    $deadline = (Get-Date).AddSeconds(3)
    while ((Get-Process -Name PlainStart -ErrorAction SilentlyContinue) -and (Get-Date) -lt $deadline) {
        Start-Sleep -Milliseconds 200
    }
    Get-Process -Name PlainStart -ErrorAction SilentlyContinue | Stop-Process -Force
}

# 1. The .NET 10 SDK must be installed.
if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw "The .NET SDK is not installed. Install it with:  winget install Microsoft.DotNet.SDK.10"
}
$sdks = & dotnet --list-sdks
if (-not ($sdks | Where-Object { $_ -match '^10\.' })) {
    throw "PlainStart needs the .NET 10 SDK. Install it with:  winget install Microsoft.DotNet.SDK.10"
}

# 2. Stop any running copy so its files can be replaced.
Stop-PlainStart

# 3. Build and copy into the install folder.
Write-Host "Building PlainStart into $installDir ..."
& dotnet publish $project -c Release -r win-x64 --self-contained false -o $installDir --nologo -v quiet
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed (exit code $LASTEXITCODE)." }
if (-not (Test-Path $exe)) { throw "Build finished but $exe is missing." }

# 4. Start with Windows (per user).
if ($NoAutostart) {
    Remove-ItemProperty -Path $runKey -Name PlainStart -ErrorAction SilentlyContinue
    Write-Host "Autostart: off (-NoAutostart)."
} else {
    Set-ItemProperty -Path $runKey -Name PlainStart -Value ('"{0}" --background' -f $exe)
    Write-Host "Autostart: on (HKCU\Software\Microsoft\Windows\CurrentVersion\Run\PlainStart)."
}

# 5. Start it now.
Start-Process -FilePath $exe -ArgumentList '--background'
Write-Host ""
Write-Host "PlainStart is installed and running. Press the Win key or click the Start button."
Write-Host "Program: $installDir"
Write-Host "Data:    $(Join-Path $env:LOCALAPPDATA 'PlainStart')"
