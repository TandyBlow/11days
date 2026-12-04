param(
    [int]$TimeScale = 30
)
# Tower-plan matrix: single (trees only), aoe, mixed, coverage; 3 seeds each at 120s.
# Keep this file ASCII-only for Windows PowerShell 5.1.
$root = Split-Path -Parent $PSScriptRoot
$runner = Join-Path $PSScriptRoot "run_r25.ps1"
$exe = Get-ChildItem (Join-Path $root "Builds\Windows") -Filter "*.exe" |
    Where-Object { $_.Name -notlike "UnityCrashHandler*" } |
    Sort-Object LastWriteTime -Descending |
    Select-Object -First 1 -ExpandProperty FullName
if (-not $exe) { throw "no executable under Builds/Windows" }

foreach ($plan in @("single", "aoe", "mixed", "coverage")) {
    foreach ($seed in 1, 2, 3) {
        Write-Output "RUN plan=$plan seed=$seed"
        & $runner -Strategy defense -Seed $seed -DayLength 120 -TimeScale $TimeScale -TowerPlan $plan -Tag "tower_$plan"
    }
}
Write-Output "TOWER MATRIX DONE"
