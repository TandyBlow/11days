# record_ending.ps1 - load a day-9 save in a player build and record the finale/ending.
# Usage: powershell -ExecutionPolicy Bypass -File Tools/evidence/record_ending.ps1 -Exe <exe> -Save <savegame.json> -Tag good
param(
    [Parameter(Mandatory = $true)][string]$Exe,
    [Parameter(Mandatory = $true)][string]$Save,
    [Parameter(Mandatory = $true)][string]$Tag,
    [int]$LeadSeconds = 100
)
$ErrorActionPreference = "Stop"
. "$PSScriptRoot\Evidence.ps1"

$root = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path
if (-not (Test-Path $Exe)) { throw "missing exe: $Exe" }
if (-not (Test-Path $Save)) { throw "missing save: $Save" }
$out = Join-Path $root ("_simshots\r33_endings\" + $Tag)
New-Item -ItemType Directory -Path $out -Force | Out-Null
$saveDir = Join-Path $out "save"
if (Test-Path $saveDir) { Remove-Item -Recurse -Force $saveDir }
New-Item -ItemType Directory -Path $saveDir -Force | Out-Null
Copy-Item $Save (Join-Path $saveDir "savegame.json")

try { Stop-Game } catch { }
Start-Sleep -Milliseconds 800
Start-Game $Exe $saveDir 1920 1080
Focus-Game | Out-Null
Start-Sleep -Milliseconds 12000
Save-Shot (Join-Path $out "menu.png") | Out-Null

Click-Mouse 960 540
Start-Sleep -Milliseconds 700
Click-Mouse 960 888
Start-Sleep -Milliseconds 1200
Click-Mouse 960 888
Start-Sleep -Milliseconds 16000
Save-Shot (Join-Path $out "loaded.png") | Out-Null

# day 9 runs 120 s; start recording a little before it ends
Start-Sleep -Seconds $LeadSeconds
$mkv = Join-Path $out "rec.mkv"
Start-Recording $mkv
for ($i = 0; $i -lt 10; $i++) {
    Start-Sleep -Seconds 20
    Save-Shot (Join-Path $out ("mark_" + $i + ".png")) | Out-Null
    Write-Item $out ("mark" + $i) ("t=+" + (($i + 1) * 20) + "s")
}
Stop-Recording $mkv
Start-Sleep -Milliseconds 500
Save-Shot (Join-Path $out "end.png") | Out-Null
Stop-Game
Remux-Recording $mkv (Join-Path $out "rec.mp4")
Write-Output ("done: " + $out)
