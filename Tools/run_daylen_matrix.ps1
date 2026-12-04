param(
    [int]$TimeScale = 30,
    [switch]$Only120,
    [string]$TagPrefix = ""
)
# Day-length matrix: 120s x 4 strategies x 3 seeds, then 90/180s defense x 3 seeds.
# Keep this file ASCII-only for Windows PowerShell 5.1.
$root = Split-Path -Parent $PSScriptRoot
$runner = Join-Path $PSScriptRoot "run_r25.ps1"
$exe = Get-ChildItem (Join-Path $root "Builds\Windows") -Filter "*.exe" |
    Where-Object { $_.Name -notlike "UnityCrashHandler*" } |
    Sort-Object LastWriteTime -Descending |
    Select-Object -First 1 -ExpandProperty FullName
if (-not $exe) { throw "no executable under Builds/Windows" }

$runs = @()
foreach ($s in @("defense", "commercial", "farm", "prosperity")) {
    foreach ($seed in 1, 2, 3) { $runs += @{ Strategy = $s; Seed = $seed; Day = 120 } }
}
if (-not $Only120) {
    foreach ($day in 90, 180) {
        foreach ($seed in 1, 2, 3) { $runs += @{ Strategy = "defense"; Seed = $seed; Day = $day } }
    }
}

foreach ($r in $runs) {
    $tag = "$($TagPrefix)daylen$($r.Day)_$($r.Strategy)"
    Write-Output "RUN day=$($r.Day) strategy=$($r.Strategy) seed=$($r.Seed)"
    & $runner -Strategy $r.Strategy -Seed $r.Seed -DayLength $r.Day -TimeScale $TimeScale -Tag $tag
}
Write-Output "MATRIX DONE"
