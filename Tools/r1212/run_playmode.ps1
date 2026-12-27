param([string]$Filter = '', [string]$Out = 'Logs\cli\tests_playmode_r1212_full.txt', [int]$Timeout = 1800, [string]$Mode = 'playmode')
$ErrorActionPreference = 'Continue'
$Project = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$Unity = Join-Path $env:LOCALAPPDATA 'Unity\bin\unity.exe'
function StatusText { (& $Unity command --project-path $Project editor status 2>$null | Out-String) }
function SetAutoTick([bool]$On) {
    $v = if ($On) { 'true' } else { 'false' }
    & $Unity command --project-path $Project editor set_auto_tick -- --enabled $v --interval-ms 16 | Out-Null
}
$argsList = @('--mode', $Mode, '--async-tests', 'true', '--timeout', "$Timeout")
if ($Filter -ne '') { $argsList += @('--filter', $Filter) }
$start = (& $Unity command --project-path $Project test run -- @argsList 2>&1 | Out-String)
if ($start -notmatch '"id"\s*:\s*"([0-9a-f]{32})"') { Write-Output $start; exit 1 }
$id = $Matches[1]
Write-Output "[r1212] test id=$id filter=$Filter"
$deadline = (Get-Date).AddSeconds($Timeout + 180)
$state = 'running'
while ((Get-Date) -lt $deadline) {
    Start-Sleep -Seconds 4
    $es = StatusText
    if ($es -match 'playMode:\s*playing' -and ($es -match 'playerLoopTicking:\s*false' -or $es -match 'frameCount:\s*1\b')) { SetAutoTick $true }
    $r = (& $Unity command --project-path $Project test status -- --id $id 2>&1 | Out-String)
    if ($r -match '(?m)^status:\s*(\w+)') {
        $state = $Matches[1]
        Write-Output ("[r1212] {0} status={1}" -f (Get-Date -Format 'HH:mm:ss'), $state)
        if ($state -notin @('running', 'queued', 'pending')) { break }
    }
}
$detail = (& $Unity command --project-path $Project test status -- --id $id --detail full 2>&1 | Out-String)
$detail | Out-File -Encoding utf8 $Out
$summary = ($detail -split "`r?`n" | Where-Object { $_ -like 'summary: *' } | Select-Object -First 1)
Write-Output "[r1212] saved $Out"
if ($summary) { Write-Output $summary }
& $Unity command --project-path $Project editor.playmode stop 2>$null | Out-Null
SetAutoTick $false
if ($summary -match '"failed":\s*(\d+)' -and [int]$Matches[1] -gt 0) { exit 8 }
exit 0
