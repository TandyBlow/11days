param(
    [int]$TimeScale = 30,
    [string]$Build = "Builds\Windows\第十一日.exe"
)
# 日长对照：120 秒跑 4 策略 x 3 种子；90/180 各跑防御 x 3 种子。
$root = Split-Path -Parent $PSScriptRoot
$runner = Join-Path $PSScriptRoot "run_r25.ps1"
$exe = Join-Path $root $Build
if (-not (Test-Path $exe)) { throw "找不到构建：$exe" }

$runs = @()
foreach ($s in @("defense", "commercial", "farm", "prosperity")) {
    foreach ($seed in 1, 2, 3) { $runs += @{ Strategy = $s; Seed = $seed; Day = 120 } }
}
foreach ($day in 90, 180) {
    foreach ($seed in 1, 2, 3) { $runs += @{ Strategy = "defense"; Seed = $seed; Day = $day } }
}

foreach ($r in $runs) {
    $tag = "daylen$($r.Day)_$($r.Strategy)"
    Write-Output "RUN day=$($r.Day) strategy=$($r.Strategy) seed=$($r.Seed)"
    & $runner -Strategy $r.Strategy -Seed $r.Seed -DayLength $r.Day -TimeScale $TimeScale -Tag $tag
}
Write-Output "MATRIX DONE"
