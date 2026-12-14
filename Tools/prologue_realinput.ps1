param(
    [string]$Scenario = "play",
    [string]$Fixture = "",
    [int]$RecordSeconds = 68,
    [string]$ExtraArgs = "",
    [string]$OutName = ""
)
$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Windows.Forms
Add-Type @"
using System;
using System.Runtime.InteropServices;
public static class PrNative {
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X; public int Y; }
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left; public int Top; public int Right; public int Bottom; }
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
    [DllImport("user32.dll")] public static extern bool MoveWindow(IntPtr hWnd, int x, int y, int w, int h, bool repaint);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);
    [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr hWnd, out RECT r);
    [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr hWnd, ref POINT p);
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint flags, uint dx, uint dy, uint data, UIntPtr extra);
    [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
    [DllImport("user32.dll")] public static extern uint MapVirtualKey(uint code, uint mapType);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
}
"@
[void][PrNative]::SetProcessDPIAware()

$project = Split-Path -Parent $PSScriptRoot
$exe = Join-Path $project "Builds\Windows_Prologue\11days_prologue.exe"
if (-not (Test-Path $exe)) { throw "missing player build: $exe" }
$tag = if ($OutName) { $OutName } else { $Scenario }
$saveDir = Join-Path $project "_simshots\prologue\saves\real_$tag"
if (Test-Path $saveDir) { Remove-Item -Recurse -Force $saveDir }
New-Item -ItemType Directory -Force $saveDir | Out-Null
if ($Fixture) {
    $fx = Join-Path $project $Fixture
    if (Test-Path $fx) { Copy-Item "$fx\*" $saveDir -Recurse -Force }
}
$out = Join-Path $project "_simshots\prologue\out\real\$tag"
New-Item -ItemType Directory -Force $out | Out-Null
$plog = Join-Path $out "player_observe.log"
$mp4 = Join-Path $out "record_$tag.mp4"
$timeline = Join-Path $out "script_timeline.txt"
"" | Out-File $timeline -Encoding UTF8
$flag = Join-Path $out "start_audio.flag"
$wav = Join-Path $out "capture_audio.wav"
$doneFlag = Join-Path $out "audio_done.flag"
foreach ($f in @($flag, $wav, $doneFlag)) { if (Test-Path $f) { Remove-Item $f -Force } }

$ffmpeg = (Get-Command ffmpeg).Source
$sw = [Diagnostics.Stopwatch]::new()
$game = $null
$ff = $null

function Note([string]$msg) {
    $line = "{0,7:F2}s {1}" -f $sw.Elapsed.TotalSeconds, $msg
    $line | Out-File $timeline -Append -Encoding UTF8
    Write-Host $line
}
function Origin() {
    $r = New-Object PrNative+RECT
    [void][PrNative]::GetClientRect($game.MainWindowHandle, [ref]$r)
    $p = New-Object PrNative+POINT
    [void][PrNative]::ClientToScreen($game.MainWindowHandle, [ref]$p)
    return @{ X = $p.X; Y = $p.Y; W = $r.Right - $r.Left; H = $r.Bottom - $r.Top }
}
function Px([double]$cx, [double]$cy) {
    $o = Origin
    $x = [int][Math]::Round($o.X + $cx * $o.W / 1920.0)
    $y = [int][Math]::Round($o.Y + $cy * $o.H / 1080.0)
    return @($x, $y)
}
function MoveTo([double]$cx, [double]$cy) {
    $p = Px $cx $cy
    [void][PrNative]::SetCursorPos($p[0], $p[1])
}
function FocusGame() {
    if ($game -ne $null -and $game.MainWindowHandle -ne [IntPtr]::Zero) {
        [void][PrNative]::SetForegroundWindow($game.MainWindowHandle)
    }
}
function ClickAt([double]$cx, [double]$cy, [string]$label) {
    FocusGame
    MoveTo $cx $cy; Start-Sleep -Milliseconds 140
    $p = Px $cx $cy
    [PrNative]::mouse_event(0x0002, 0, 0, 0, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 70
    [PrNative]::mouse_event(0x0004, 0, 0, 0, [UIntPtr]::Zero)
    Note "click $label ($($p[0]),$($p[1]))"
}
function DoubleClickAt([double]$cx, [double]$cy, [string]$label) {
    FocusGame
    MoveTo $cx $cy; Start-Sleep -Milliseconds 120
    $p = Px $cx $cy
    for ($i = 0; $i -lt 2; $i++) {
        [PrNative]::mouse_event(0x0002, 0, 0, 0, [UIntPtr]::Zero)
        Start-Sleep -Milliseconds 35
        [PrNative]::mouse_event(0x0004, 0, 0, 0, [UIntPtr]::Zero)
        Start-Sleep -Milliseconds 55
    }
    Note "doubleclick $label ($($p[0]),$($p[1]))"
}
function Key([byte]$vk, [string]$name) {
    FocusGame
    $scan = [byte]([PrNative]::MapVirtualKey($vk, 0) -band 0xFF)
    $ext = 0
    if ($vk -ge 0x25 -and $vk -le 0x28) { $ext = 1 }
    [PrNative]::keybd_event($vk, $scan, $ext, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 80
    [PrNative]::keybd_event($vk, $scan, $ext -bor 2, [UIntPtr]::Zero)
    Note "key $name scan=$scan ext=$ext"
}
$VK = @{ Left = 0x25; Up = 0x26; Right = 0x27; Down = 0x28; Esc = 0x1B; Enter = 0x0D; Space = 0x20 }

try {
    $argList = @(
        "-plRealOut", $out, "-plRealAudioDur", "$($RecordSeconds + 1)",
        "-wlSaveDir", $saveDir,
        "-screen-width", "1280", "-screen-height", "720", "-screen-fullscreen", "0",
        "-logFile", $plog
    )
    if ($ExtraArgs) { $argList += ($ExtraArgs -split ' ') }
    $game = Start-Process -FilePath $exe -ArgumentList $argList -WorkingDirectory (Split-Path $exe) -PassThru
    $sw.Restart()
    for ($i = 0; $i -lt 150 -and $game.MainWindowHandle -eq 0; $i++) {
        Start-Sleep -Milliseconds 200
        $game.Refresh()
    }
    if ($game.MainWindowHandle -eq 0) { throw "game window not found" }
    [void][PrNative]::ShowWindow($game.MainWindowHandle, 5)
    [void][PrNative]::MoveWindow($game.MainWindowHandle, 100, 40, 1296, 767, $true)
    Start-Sleep -Milliseconds 400
    $o0 = Origin
    if ($o0.W -ne 1280 -or $o0.H -ne 720) {
        [void][PrNative]::MoveWindow($game.MainWindowHandle, 100, 40, 1296 + (1280 - $o0.W), 767 + (720 - $o0.H), $true)
        Start-Sleep -Milliseconds 400
    }
    [void][PrNative]::SetForegroundWindow($game.MainWindowHandle)
    [void][PrNative]::SetWindowPos($game.MainWindowHandle, [IntPtr](-1), 0, 0, 0, 0, 0x0003)
    Start-Sleep -Milliseconds 300
    $fg = [PrNative]::GetForegroundWindow()
    $o = Origin
    Note "window hwnd=$($game.MainWindowHandle) fg=$fg foregroundOk=$($fg -eq $game.MainWindowHandle) topmost=True client=$($o.X),$($o.Y) $($o.W)x$($o.H)"
    if ($o.W -ne 1280 -or $o.H -ne 720) { throw "unexpected client size $($o.W)x$($o.H)" }

    MoveTo 960 520
    $ffArgs = @(
        "-y", "-hide_banner", "-loglevel", "warning",
        "-f", "gdigrab", "-framerate", "30", "-draw_mouse", "1",
        "-offset_x", "$($o.X)", "-offset_y", "$($o.Y)", "-video_size", "1280x720", "-i", "desktop",
        "-c:v", "libx264", "-preset", "veryfast", "-crf", "18", "-pix_fmt", "yuv420p",
        "-t", "$RecordSeconds", $mp4
    )
    $ff = Start-Process -FilePath $ffmpeg -ArgumentList $ffArgs -PassThru -WindowStyle Hidden
    Note "ffmpeg start pid=$($ff.Id) dur=${RecordSeconds}s (video; audio from in-player listener tap)"
    Start-Sleep -Milliseconds 250
    Set-Content -Path $flag -Value "1" -Encoding ASCII
    Note "audio flag written; scenario $Scenario begin"
    Start-Sleep -Milliseconds 950
    [void][PrNative]::SetForegroundWindow($game.MainWindowHandle)

    if ($Scenario -eq "play") {
        Start-Sleep -Milliseconds 2800
        MoveTo 960 735; Start-Sleep -Milliseconds 900
        MoveTo 960 853; Start-Sleep -Milliseconds 500
        MoveTo 960 735; Start-Sleep -Milliseconds 400
        ClickAt 960 735 "new-day"
        Start-Sleep -Milliseconds 6300
        ClickAt 960 560 "advance-call"
        Start-Sleep -Milliseconds 1700
        ClickAt 960 560 "advance-call2"
        Start-Sleep -Milliseconds 4400
        ClickAt 960 560 "advance-awake"
        Start-Sleep -Milliseconds 2200
        ClickAt 960 560 "advance-beach"
        Start-Sleep -Milliseconds 1300
        ClickAt 533 954 "choose-b"
        Start-Sleep -Milliseconds 2500
        ClickAt 960 560 "advance-answerB"
        Start-Sleep -Milliseconds 3300
        ClickAt 960 560 "advance-intro"
        Start-Sleep -Milliseconds 2100
        ClickAt 1450 260 "blank-sky-cg02"
        Start-Sleep -Milliseconds 2400
        ClickAt 746 933 "palm-click"
        Start-Sleep -Milliseconds 3100
        ClickAt 960 560 "advance-view"
        Start-Sleep -Milliseconds 3000
        ClickAt 960 560 "advance-dream"
        Start-Sleep -Milliseconds 3400
        ClickAt 960 560 "advance-invite"
        # 入岛：鼠标停在房屋上跨过云散与第一日标题，确认无悬停提示/无 HUD 遮挡
        Start-Sleep -Milliseconds 2000
        MoveTo 960 560; Note "hover-house-over-title"
        Start-Sleep -Milliseconds 5800
        MoveTo 1804 1024; Start-Sleep -Milliseconds 1400
        Start-Sleep -Milliseconds 4600
        ClickAt 1804 1024 "open-build-menu"
        Start-Sleep -Milliseconds 1600
        ClickAt 1020 800 "road-tab"
        Start-Sleep -Milliseconds 550
        ClickAt 754 941 "road-card"
        Start-Sleep -Milliseconds 1000
        MoveTo 1470 771
        Start-Sleep -Milliseconds 700
        ClickAt 1470 771 "place-road"
        Start-Sleep -Milliseconds 1200
        ClickAt 1804 1024 "cancel-build"
        Start-Sleep -Milliseconds 1600
        ClickAt 778 741 "collect-rent-bubble"
        Start-Sleep -Milliseconds 2600
        # 教程结束后：悬停恢复 + 首次有效点击（打开建造菜单）
        MoveTo 960 560; Note "hover-house-after-tutorial"
        Start-Sleep -Milliseconds 1300
        ClickAt 1804 1024 "open-build-menu-after-tutorial"
        Start-Sleep -Milliseconds 1400
        ClickAt 1804 1024 "close-build-menu"
        Start-Sleep -Milliseconds 1200
    }
    elseif ($Scenario -eq "savemenu") {
        Start-Sleep -Milliseconds 3000
        ClickAt 960 853 "new-day-with-save"
        Start-Sleep -Milliseconds 1400
        Key $VK.Esc "esc-cancel-confirm"
        Start-Sleep -Milliseconds 1200
        MoveTo 960 735; Start-Sleep -Milliseconds 400
        ClickAt 960 853 "new-day-with-save-again"
        Start-Sleep -Milliseconds 1200
        Key $VK.Right "right-to-ok"
        Start-Sleep -Milliseconds 450
        Key $VK.Enter "enter-confirm-ok"
        Start-Sleep -Milliseconds 4500
    }
    elseif ($Scenario -eq "continue") {
        Start-Sleep -Milliseconds 3000
        ClickAt 960 735 "continue"
        Start-Sleep -Milliseconds 6000
    }
    elseif ($Scenario -eq "ngplus") {
        Start-Sleep -Milliseconds 3000
        MoveTo 960 853; Start-Sleep -Milliseconds 600
        ClickAt 960 853 "new-cycle"
        Start-Sleep -Milliseconds 1200
        Key $VK.Right "right-to-ok"
        Start-Sleep -Milliseconds 450
        Key $VK.Enter "enter-confirm-ok"
        Start-Sleep -Milliseconds 6300
        ClickAt 960 560 "advance-call"
        Start-Sleep -Milliseconds 1700
        ClickAt 960 560 "advance-call2"
        Start-Sleep -Milliseconds 4500
    }
    elseif ($Scenario -eq "skip") {
        Start-Sleep -Milliseconds 3000
        ClickAt 960 735 "new-day"
        Start-Sleep -Milliseconds 6300
        ClickAt 1820 57 "skip-button"
        Start-Sleep -Milliseconds 4500
    }
    elseif ($Scenario -eq "doubleclick") {
        Start-Sleep -Milliseconds 3000
        DoubleClickAt 960 735 "new-day-double"
        Start-Sleep -Milliseconds 5000
    }
    elseif ($Scenario -eq "noprologue") {
        Start-Sleep -Milliseconds 3000
        ClickAt 960 735 "new-game-legacy"
        Start-Sleep -Milliseconds 6000
    }
    elseif ($Scenario -eq "tailskip") {
        Start-Sleep -Milliseconds 2800
        MoveTo 960 735; Start-Sleep -Milliseconds 900
        ClickAt 960 735 "new-day"
        Start-Sleep -Milliseconds 6300
        ClickAt 960 560 "advance-call"
        Start-Sleep -Milliseconds 1700
        ClickAt 960 560 "advance-call2"
        Start-Sleep -Milliseconds 4400
        ClickAt 960 560 "advance-awake"
        Start-Sleep -Milliseconds 2200
        ClickAt 960 560 "advance-beach"
        Start-Sleep -Milliseconds 1300
        Key $VK.Space "space-choose-a"
        Start-Sleep -Milliseconds 2500
        ClickAt 960 560 "advance-answerA"
        Start-Sleep -Milliseconds 3300
        ClickAt 960 560 "advance-intro"
        Start-Sleep -Milliseconds 2100
        ClickAt 1450 260 "blank-sky-cg02"
        Start-Sleep -Milliseconds 2400
        ClickAt 746 933 "palm-click"
        Start-Sleep -Milliseconds 3100
        ClickAt 960 560 "advance-view"
        Start-Sleep -Milliseconds 3000
        ClickAt 960 560 "advance-dream"
        Start-Sleep -Milliseconds 3400
        ClickAt 960 560 "advance-invite"
        Start-Sleep -Milliseconds 5600
        ClickAt 1820 57 "tail-skip-button"
        Start-Sleep -Milliseconds 2500
    }
    else { throw "unknown scenario $Scenario" }
    Note "scenario done"

    if ($ff -ne $null) {
        try { $ff.WaitForExit(($RecordSeconds + 10) * 1000) | Out-Null } catch { }
    }
    for ($i = 0; $i -lt 40 -and -not (Test-Path $doneFlag); $i++) { Start-Sleep -Milliseconds 250 }
    if (-not $game.HasExited) {
        $game.CloseMainWindow() | Out-Null
        Start-Sleep -Milliseconds 1200
        if (-not $game.HasExited) { $game.Kill() }
    }
    Note "game exited=$($game.HasExited) audioDone=$(Test-Path $doneFlag)"
    if (Test-Path $wav) {
        $av = Join-Path $out "record_${tag}_av.mp4"
        $avArgs = @("-y", "-hide_banner", "-loglevel", "error", "-i", $mp4, "-i", $wav,
            "-map", "0:v", "-map", "1:a", "-c:v", "copy", "-c:a", "aac", "-b:a", "192k",
            "-t", "$RecordSeconds", $av)
        $mp = Start-Process -FilePath $ffmpeg -ArgumentList $avArgs -PassThru -Wait
        Note "mux exit=$($mp.ExitCode) -> $av"
    }
    else { Note "no capture_audio.wav; audio missing" }
    Note "finished"
}
finally {
    if ($ff -ne $null -and -not $ff.HasExited) { try { $ff.Kill() } catch { } }
    if ($game -ne $null -and -not $game.HasExited) { try { $game.Kill() } catch { } }
    [void][PrNative]::SetCursorPos(742, 496)
}
Get-ChildItem $out | Select-Object Name, Length | Format-Table -AutoSize | Out-String | Write-Host
