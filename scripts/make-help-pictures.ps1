<#
.SYNOPSIS
    Draws the pictures in "How to use PlainStart" (src\PlainStart\Help\*.png) and the README's
    pictures (docs\images\*.png) from PlainStart's real controls with sample content. Run it after
    changing how the menu looks, then rebuild.

.NOTES
    Uses sample apps and groups only; never reads or writes PlainStart's own layout, usage or picture.
    While it runs, a few menus open on screen for a moment while they are captured.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File scripts\make-help-pictures.ps1
#>
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
$tool = Join-Path $repo 'tools\PlainStart.HelpPictures\PlainStart.HelpPictures.csproj'
$out  = Join-Path $repo 'src\PlainStart\Help'
$readme = Join-Path $repo 'docs\images'

& dotnet run --project $tool -c Release -- $out $readme
if ($LASTEXITCODE -ne 0) { throw "Drawing the help pictures failed (exit code $LASTEXITCODE)." }
