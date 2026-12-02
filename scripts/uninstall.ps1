<#
.SYNOPSIS
    Removes PlainStart and everything it, or Windows on its behalf, stored for the current user.

.DESCRIPTION
    No admin rights needed. Removes:
      1. the running PlainStart (asked to quit, stopped after 3 seconds)
      2. HKCU\Software\Microsoft\Windows\CurrentVersion\Run  value "PlainStart"
      3. HKCU\...\Explorer\StartupApproved\Run              value "PlainStart" (Windows adds it if
         startup was toggled in Settings or Task Manager)
      4. HKCU\Control Panel\NotifyIconSettings\<id>         keys whose ExecutablePath is a PlainStart.exe
         (Windows creates one per tray icon)
      5. MuiCache and Compatibility Assistant values that name a PlainStart.exe
         (or PlainStart-Setup.exe), and the Installed-apps entry under ...\Uninstall\PlainStart;
         the "Pin to PlainStart" menu entries under HKCU\Software\Classes\{Directory,Drive,*}\shell
         (and those parent keys too, if nothing else is left in them)
      6. %LOCALAPPDATA%\Programs\PlainStart   (the program)
      7. %LOCALAPPDATA%\PlainStart            (settings, layout, usage, log)
    Items 4 and 5 match any file named PlainStart.exe, so development builds are cleaned up too.
    Windows' own admin-only usage records (Prefetch, BAM) are not touched.

.PARAMETER DryRun
    Only print what would be removed.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File scripts\uninstall.ps1 -DryRun
#>
[CmdletBinding()]
param(
    [switch]$DryRun
)

$ErrorActionPreference = 'Stop'

$installDir = Join-Path $env:LOCALAPPDATA 'Programs\PlainStart'
$dataDir    = Join-Path $env:LOCALAPPDATA 'PlainStart'
$hkcu       = [Microsoft.Win32.Registry]::CurrentUser

function Report([string]$state, [string]$what) {
    Write-Host ("{0,-14} {1}" -f $state, $what)
}

function Test-IsPlainStartExe([string]$path) {
    if (-not $path) { return $false }
    $clean = $path.Trim('"')
    $name = [System.IO.Path]::GetFileName($clean)
    return ($name -ieq 'PlainStart.exe') -or ($name -like 'PlainStart-Setup*.exe')
}

function Remove-Value([string]$subKey, [string]$name) {
    $key = $hkcu.OpenSubKey($subKey, (-not $DryRun))
    if ($null -eq $key -or $null -eq $key.GetValue($name)) {
        Report 'absent:' "HKCU\$subKey\$name"
    } elseif ($DryRun) {
        Report 'would remove:' "HKCU\$subKey\$name"
    } else {
        $key.DeleteValue($name)
        Report 'removed:' "HKCU\$subKey\$name"
    }
    if ($key) { $key.Close() }
}

function Remove-ValuesNamingPlainStart([string]$subKey) {
    $key = $hkcu.OpenSubKey($subKey, (-not $DryRun))
    if ($null -eq $key) { Report 'absent:' "HKCU\$subKey"; return }
    $names = @($key.GetValueNames() | Where-Object { $_ -match '(?i)\\PlainStart(-Setup[^\\]*)?\.exe(\.|$)' })
    if ($names.Count -eq 0) { Report 'absent:' "HKCU\$subKey (no PlainStart values)" }
    foreach ($n in $names) {
        if ($DryRun) { Report 'would remove:' "HKCU\$subKey\$n" }
        else { $key.DeleteValue($n); Report 'removed:' "HKCU\$subKey\$n" }
    }
    $key.Close()
}

function Remove-Folder([string]$path) {
    if (-not (Test-Path -LiteralPath $path)) { Report 'absent:' $path; return }
    if ($DryRun) { Report 'would remove:' $path; return }
    Remove-Item -LiteralPath $path -Recurse -Force
    Report 'removed:' $path
}

# 1. Stop PlainStart.
$running = @(Get-Process -Name PlainStart -ErrorAction SilentlyContinue)
if ($running.Count -eq 0) {
    Report 'absent:' 'running PlainStart'
} elseif ($DryRun) {
    Report 'would stop:' ("PlainStart (pid " + (($running | ForEach-Object { $_.Id }) -join ', ') + ")")
} else {
    foreach ($p in $running) { try { if ($p.Path) { & $p.Path --quit } } catch { } }
    $deadline = (Get-Date).AddSeconds(3)
    while ((Get-Process -Name PlainStart -ErrorAction SilentlyContinue) -and (Get-Date) -lt $deadline) {
        Start-Sleep -Milliseconds 200
    }
    Get-Process -Name PlainStart -ErrorAction SilentlyContinue | Stop-Process -Force
    Report 'stopped:' 'PlainStart'
}

# 2-3. Autostart entries.
Remove-Value 'Software\Microsoft\Windows\CurrentVersion\Run' 'PlainStart'
Remove-Value 'Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run' 'PlainStart'

# 4. Tray icon bookkeeping.
$trayRoot = 'Control Panel\NotifyIconSettings'
$tray = $hkcu.OpenSubKey($trayRoot, (-not $DryRun))
$found = 0
if ($tray) {
    foreach ($id in $tray.GetSubKeyNames()) {
        $sub = $tray.OpenSubKey($id)
        $path = if ($sub) { $sub.GetValue('ExecutablePath') } else { $null }
        if ($sub) { $sub.Close() }
        if (Test-IsPlainStartExe $path) {
            $found++
            if ($DryRun) { Report 'would remove:' "HKCU\$trayRoot\$id ($path)" }
            else { $tray.DeleteSubKeyTree($id); Report 'removed:' "HKCU\$trayRoot\$id ($path)" }
        }
    }
    $tray.Close()
}
if ($found -eq 0) { Report 'absent:' "HKCU\$trayRoot (no PlainStart icons)" }

# 5. Program-name caches Windows keeps for any program you run.
Remove-ValuesNamingPlainStart 'Software\Classes\Local Settings\Software\Microsoft\Windows\Shell\MuiCache'
Remove-ValuesNamingPlainStart 'Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Compatibility Assistant\Store'

# "Pin to PlainStart" in Explorer's right-click menu (folders, drives, files).
function Remove-KeyIfEmpty([string]$subKey) {
    $key = $hkcu.OpenSubKey($subKey)
    if ($null -eq $key) { return }
    $empty = ($key.SubKeyCount -eq 0) -and ($key.ValueCount -eq 0)
    $key.Close()
    if ($empty) { $hkcu.DeleteSubKey($subKey, $false); Report 'removed:' "HKCU\$subKey (empty)" }
}
foreach ($verbKey in @('Software\Classes\Directory\shell\PlainStart.Pin',
                       'Software\Classes\Drive\shell\PlainStart.Pin',
                       'Software\Classes\*\shell\PlainStart.Pin')) {
    if ($null -eq $hkcu.OpenSubKey($verbKey)) { Report 'absent:' "HKCU\$verbKey" }
    elseif ($DryRun) { Report 'would remove:' "HKCU\$verbKey" }
    else {
        $hkcu.DeleteSubKeyTree($verbKey); Report 'removed:' "HKCU\$verbKey"
        # Registering may have created ...\shell and ...\Directory etc.; drop them again if now empty.
        $shellKey = $verbKey.Substring(0, $verbKey.LastIndexOf('\'))
        Remove-KeyIfEmpty $shellKey
        Remove-KeyIfEmpty $shellKey.Substring(0, $shellKey.LastIndexOf('\'))
    }
}

# Installed-apps entry written by PlainStart-Setup.exe.
$uninstallKey = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\PlainStart'
if ($null -eq $hkcu.OpenSubKey($uninstallKey)) { Report 'absent:' "HKCU\$uninstallKey" }
elseif ($DryRun) { Report 'would remove:' "HKCU\$uninstallKey" }
else { $hkcu.DeleteSubKeyTree($uninstallKey); Report 'removed:' "HKCU\$uninstallKey" }

# 6-7. Files.
Remove-Folder $installDir
Remove-Folder $dataDir

Write-Host ""
if ($DryRun) {
    Write-Host "Dry run: nothing was changed."
} else {
    Write-Host "PlainStart is uninstalled. The Win key and Start button now open Windows' own Start menu."
}
