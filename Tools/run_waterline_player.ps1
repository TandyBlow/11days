param(
    [string]$Mode = "stills",
    [string]$State = "save",
    [string]$Out = "",
    [int]$Width = 1280,
    [int]$Height = 720
)
$ErrorActionPreference = "Stop"
$project = Split-Path -Parent $PSScriptRoot
$exe = Join-Path $project "Builds\Windows_Waterline_R2\11days_waterline.exe"
if (-not (Test-Path $exe)) { throw "missing player build: $exe" }

$srcSave = Join-Path $project "_simshots\waterline_saves\$State"
$saveDir = Join-Path $project "_simshots\waterline_player_saves\$State"
if (Test-Path $saveDir) { Remove-Item -Recurse -Force $saveDir }
New-Item -ItemType Directory -Force $saveDir | Out-Null
if (Test-Path $srcSave) { Copy-Item "$srcSave\*" $saveDir -Recurse -Force }

if ([string]::IsNullOrWhiteSpace($Out)) { $Out = Join-Path $project "_simshots\waterline_player\${Mode}_$State" }
New-Item -ItemType Directory -Force $Out | Out-Null
$log = Join-Path $Out "player_stdout.log"

$argv = @(
    "-wlMode", $Mode,
    "-wlState", $State,
    "-wlOut", $Out,
    "-wlSaveDir", $saveDir,
    "-screen-width", $Width,
    "-screen-height", $Height,
    "-screen-fullscreen", "0",
    "-logFile", $log
)
Write-Host "launch $Mode/$State -> $Out"
$p = Start-Process -FilePath $exe -ArgumentList $argv -WorkingDirectory (Split-Path $exe) -PassThru -Wait
Write-Host "exit=$($p.ExitCode)"
Get-ChildItem $Out | Select-Object Name, Length | Format-Table -AutoSize | Out-String | Write-Host
if (Test-Path $log) { Get-Content $log -Tail 40 | Write-Host }
