param(
    [string]$Strategy = "adaptive",
    [int]$Seed = 1,
    [int]$DayLength = 120,
    [int]$TimeScale = 30,
    [string]$BuildMode = "normal",
    [string]$TowerPlan = "mixed",
    [string]$FixedPlan = "",
    [int]$MaxBuild = 60,
    [switch]$IgnoreKira,
    [switch]$NgPlus,
    [string]$Tag = ""
)

# Keep this file ASCII-only: Windows PowerShell 5.1 reads UTF-8 without BOM as ANSI,
# and non-ASCII comments can swallow the next line.
$root = Split-Path -Parent $PSScriptRoot
$tag = if ($Tag) { $Tag } else { "${Strategy}_d${DayLength}_s${Seed}" }
$run = "_r25$tag"
$csv = Join-Path $root "Acceptance_20261202\logs\strategy_${Strategy}${run}_s${Seed}.csv"
if (Test-Path $csv) { Remove-Item $csv -Force }

$argList = @(
    "-batchmode", "-nographics", "-autoplay",
    "-autostrategy", $Strategy,
    "-seed", $Seed,
    "-daylen", $DayLength,
    "-timescale", $TimeScale,
    "-maxbuild", $MaxBuild,
    "-autorun", $run
)
if ($IgnoreKira) { $argList += "-ignorekira" }
if ($NgPlus) { $argList += "-ngplus" }
if ($BuildMode -ne "normal") { $argList += @("-buildmode", $BuildMode) }
if ($TowerPlan -ne "mixed") { $argList += @("-towerplan", $TowerPlan) }
if ($FixedPlan) { $argList += @("-fixedplan", $FixedPlan) }

# Resolve the exe by wildcard; the game exe name is non-ASCII.
$exe = Get-ChildItem (Join-Path $root "Builds\Windows") -Filter "*.exe" |
    Where-Object { $_.Name -notlike "UnityCrashHandler*" } |
    Sort-Object LastWriteTime -Descending |
    Select-Object -First 1 -ExpandProperty FullName
if (-not $exe) { throw "no executable under Builds/Windows" }

$p = Start-Process -FilePath $exe -ArgumentList $argList -PassThru -WindowStyle Hidden
$deadline = (Get-Date).AddMinutes(10)
while ((Get-Date) -lt $deadline) {
    Start-Sleep -Seconds 3
    if (-not (Get-Process -Id $p.Id -ErrorAction SilentlyContinue)) { break }
    if ((Test-Path $csv) -and (Select-String -Path $csv -Pattern "ENDING:" -Quiet)) { break }
}
if (Get-Process -Id $p.Id -ErrorAction SilentlyContinue) { Stop-Process -Id $p.Id -Force }
Write-Output "CSV=$csv"
