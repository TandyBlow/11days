# compare_r31.ps1 - same-save / same-camera / same-resolution before-after shots.
# Usage: powershell -ExecutionPolicy Bypass -File Tools/evidence/compare_r31.ps1 -BeforeExe <path> -AfterExe <path>
param(
    [Parameter(Mandatory = $true)][string]$BeforeExe,
    [Parameter(Mandatory = $true)][string]$AfterExe
)
$ErrorActionPreference = "Stop"
. "$PSScriptRoot\Evidence.ps1"

$root = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path
$fixture = Join-Path $root "_simshots\r30_accept\save_dense\savegame.json"
$out = Join-Path $root "_simshots\r31_compare"
if (-not (Test-Path $fixture)) { throw "missing fixture save: $fixture" }
New-Item -ItemType Directory -Path $out -Force | Out-Null

function Stop-Existing {
    try { Stop-Game } catch { }
    Start-Sleep -Milliseconds 900
}

function Capture([string]$exe, [string]$tag, [int]$w, [int]$h) {
    if (-not (Test-Path $exe)) { throw "missing exe: $exe" }
    $saveDir = Join-Path $out ("save_" + $tag + "_" + $w)
    if (Test-Path $saveDir) { Remove-Item -Recurse -Force $saveDir }
    New-Item -ItemType Directory -Path $saveDir -Force | Out-Null
    Copy-Item $fixture (Join-Path $saveDir "savegame.json")

    Stop-Existing
    Start-Game $exe $saveDir $w $h
    Focus-Game | Out-Null
    # splash scene runs before the main menu; wait it out
    Start-Sleep -Milliseconds 12000
    Save-Shot (Join-Path $out ($tag + "_" + $w + "_menu.png")) | Out-Null

    # first click activates the window, then press "旧的时光 / 继续" twice;
    # the second press is swallowed by the load fade if the first one already worked
    Click-Mouse ([int]($w / 2)) ([int]($h * 0.5))
    Start-Sleep -Milliseconds 700
    $cx = [int]($w / 2)
    $cy = [int]($h * 0.822)
    Click-Mouse $cx $cy
    Start-Sleep -Milliseconds 1200
    Click-Mouse $cx $cy
    Start-Sleep -Milliseconds 16000
    Save-Shot (Join-Path $out ($tag + "_" + $w + ".png")) | Out-Null
    Stop-Game
    Start-Sleep -Milliseconds 900
}

Capture $BeforeExe "before" 1920 1080
Capture $AfterExe "after" 1920 1080
Capture $BeforeExe "before" 1280 720
Capture $AfterExe "after" 1280 720
Write-Output ("done: " + $out)
