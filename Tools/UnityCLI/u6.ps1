# Unity 6 编辑器的日常 CLI 入口（需先安装官方 unity CLI 1.4.0+）
param(
    [Parameter(Mandatory = $true)]
    [ValidateSet('version', 'open', 'status', 'compile', 'eval', 'test-editmode', 'test-playmode', 'capture', 'build', 'recover', 'close')]
    [string]$Action,
    [string]$Out = '',
    [string]$File = '',
    [string]$Code = '',
    [int]$Width = 1280,
    [int]$Height = 720,
    [int]$Timeout = 1800
)
$ErrorActionPreference = 'Stop'
$Project = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$Unity = Join-Path $env:LOCALAPPDATA 'Unity\bin\unity.exe'
$Logs = Join-Path $Project 'Logs\cli'
if (-not (Test-Path $Unity)) { throw "unity CLI 未安装: $Unity" }
if (-not (Test-Path $Logs)) { New-Item -ItemType Directory -Force -Path $Logs | Out-Null }

function EditorStatusText {
    $prev = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try { $t = (& $Unity command --project-path $Project editor status 2>$null | Out-String) } catch { $t = '' }
    $ErrorActionPreference = $prev
    return $t
}

function EnsureEditor {
    $st = EditorStatusText
    if ($st -notmatch 'status:\s*ready') {
        Write-Output '[u6] editor not ready, opening batchmode editor...'
        & $Unity open $Project --batchmode --until-ready --timeout ($Timeout + 60) --format json | Out-Host
    }
}

function SetAutoTick([bool]$On) {
    $v = if ($On) { 'true' } else { 'false' }
    & $Unity command --project-path $Project editor set_auto_tick -- --enabled $v --interval-ms 16 | Out-Null
}

switch ($Action) {
    'version' {
        & $Unity --version
        & $Unity editors -i --format json
        & $Unity license
    }
    'open' {
        & $Unity open $Project --batchmode --until-ready --timeout ($Timeout + 60) --format json
    }
    'status' {
        & $Unity status --project-path $Project --format json
        & $Unity command --project-path $Project editor status
    }
    'compile' {
        $o = & $Unity recompile --project-path $Project --format json
        $o
        if ($o -match '"success":\s*false') { exit 6 }
    }
    'eval' {
        if ($File -ne '') {
            $fp = (Resolve-Path $File).Path
            & $Unity command --project-path $Project script eval -- --file $fp
        } elseif ($Code -ne '') {
            & $Unity command --project-path $Project script eval -- --code $Code
        } else {
            throw 'eval 需要 -File 或 -Code（PowerShell 下含双引号的代码请写入文件用 -File）'
        }
    }
    'test-editmode' {
        if ($Out -eq '') { $Out = Join-Path $Logs 'tests_editmode.xml' }
        & $Unity test $Project --mode EditMode --output $Out --timeout $Timeout --format json
    }
    'test-playmode' {
        $prev = $ErrorActionPreference
        $ErrorActionPreference = 'Continue'
        try {
            EnsureEditor
            SetAutoTick $true
            $start = (& $Unity command --project-path $Project test run -- --mode playmode --async-tests true --timeout $Timeout 2>&1 | Out-String)
            if ($start -notmatch '"id"\s*:\s*"([0-9a-f]{32})"') { Write-Output $start; exit 1 }
            $id = $Matches[1]
            Write-Output "[u6] playmode test id=$id"
            $deadline = (Get-Date).AddSeconds($Timeout + 180)
            $state = 'running'
            while ((Get-Date) -lt $deadline) {
                Start-Sleep -Seconds 4
                $es = EditorStatusText
                if ($es -match 'playMode:\s*playing' -and ($es -match 'playerLoopTicking:\s*false' -or $es -match 'frameCount:\s*1\b')) {
                    # 测试框架进入 Play Mode 并域重载后，首次 auto_tick 可能失效，需要再次开启
                    SetAutoTick $true
                }
                $r = (& $Unity command --project-path $Project test status -- --id $id 2>&1 | Out-String)
                if ($r -match '(?m)^status:\s*(\w+)') {
                    $state = $Matches[1]
                    Write-Output ("[u6] {0} test status={1}" -f (Get-Date -Format 'HH:mm:ss'), $state)
                    if ($state -notin @('running', 'queued', 'pending')) { break }
                }
            }
            $detail = (& $Unity command --project-path $Project test status -- --id $id --detail full 2>&1 | Out-String)
            if ($Out -eq '') { $Out = Join-Path $Logs 'tests_playmode_pipeline.txt' }
            $detail | Out-File -Encoding utf8 $Out
            $summaryLine = ($detail -split "`r?`n" | Where-Object { $_ -like 'summary: *' } | Select-Object -First 1)
            Write-Output "[u6] saved $Out"
            if ($summaryLine) { Write-Output $summaryLine }
            & $Unity command --project-path $Project editor.playmode stop 2>$null | Out-Null
            SetAutoTick $false
            $mf = [regex]::Match($summaryLine, '"failed":\s*(\d+)')
            if ($mf.Success -and [int]$mf.Groups[1].Value -gt 0) { exit 8 }
        } finally {
            $ErrorActionPreference = $prev
        }
    }
    'capture' {
        $prev = $ErrorActionPreference
        $ErrorActionPreference = 'Continue'
        try {
            EnsureEditor
            & $Unity command --project-path $Project scene open -- --path 'Assets/Scenes/MainMenu_Waterline.unity' 2>$null | Out-Null
            SetAutoTick $true
            & $Unity command --project-path $Project editor.playmode start 2>$null | Out-Null
            & $Unity status --until-ready --project-path $Project --format json 2>$null | Out-Null
            for ($i = 0; $i -lt 30; $i++) {
                Start-Sleep -Milliseconds 300
                $es = EditorStatusText
                if ($es -match 'playMode:\s*playing' -and $es -match 'frameCount:\s*(\d+)' -and [int]$Matches[1] -gt 10) { break }
                if ($es -match 'playerLoopTicking:\s*false') { SetAutoTick $true }
            }
            $relOut = 'Logs/u6_gameview.png'
            if ($Out -ne '') {
                $full = [IO.Path]::GetFullPath($Out)
                if ($full.StartsWith($Project, [StringComparison]::OrdinalIgnoreCase)) {
                    $relOut = $full.Substring($Project.Length).TrimStart('\').Replace('\', '/')
                } else { $relOut = $full.Replace('\', '/') }
            }
            & $Unity command --project-path $Project capture game_view -- --source screen --width $Width --height $Height --output-path $relOut
            & $Unity command --project-path $Project editor.playmode stop 2>$null | Out-Null
            SetAutoTick $false
        } finally {
            $ErrorActionPreference = $prev
        }
    }
    'build' {
        if ($Out -eq '') { $Out = Join-Path $Project 'Builds\Windows_Unity6\第十一日.exe' }
        $log = Join-Path $Logs ('build_' + (Get-Date -Format 'yyyyMMdd_HHmmss') + '.log')
        & $Unity build $Project --target StandaloneWindows64 --execute-method R7BuildTool.BuildUnity6ReleaseBatch --output $Out --log-file $log --format json
    }
    'recover' {
        $prev = $ErrorActionPreference
        $ErrorActionPreference = 'Continue'
        try {
            & $Unity status --project-path $Project --format json 2>$null | Out-Host
            & $Unity close $Project --force --format json 2>$null | Out-Host
            & $Unity open $Project --batchmode --until-ready --timeout ($Timeout + 60) --format json | Out-Host
            & $Unity command --project-path $Project editor status
        } finally {
            $ErrorActionPreference = $prev
        }
    }
    'close' {
        & $Unity close $Project --format json
    }
}
if ($LASTEXITCODE -ne $null -and $LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
