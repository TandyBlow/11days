param(
    [string]$Scenario = "main",
    [string]$State = "save",
    [int]$RecordSeconds = 38
)
$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Windows.Forms
Add-Type @"
using System;
using System.Runtime.InteropServices;
public static class WlNative {
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X; public int Y; }
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left; public int Top; public int Right; public int Bottom; }
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
    [DllImport("user32.dll")] public static extern bool MoveWindow(IntPtr hWnd, int x, int y, int w, int h, bool repaint);
    [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr hWnd, out RECT r);
    [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr hWnd, ref POINT p);
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint flags, uint dx, uint dy, uint data, UIntPtr extra);
    [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
    [DllImport("user32.dll")] public static extern uint MapVirtualKey(uint code, uint mapType);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
}
"@
[void][WlNative]::SetProcessDPIAware()

$project = Split-Path -Parent $PSScriptRoot
$exe = Join-Path $project "Builds\Windows_Waterline_R3\11days_waterline.exe"
if (-not (Test-Path $exe)) { throw "missing player build: $exe" }
$srcSave = Join-Path $project "_simshots\waterline_saves\$State"
$saveDir = Join-Path $project "_simshots\waterline_player_saves\real_$State"
if (Test-Path $saveDir) { Remove-Item -Recurse -Force $saveDir }
New-Item -ItemType Directory -Force $saveDir | Out-Null
if (Test-Path $srcSave) { Copy-Item "$srcSave\*" $saveDir -Recurse -Force }
$out = Join-Path $project "_simshots\waterline_r3\real\$Scenario"
New-Item -ItemType Directory -Force $out | Out-Null
$plog = Join-Path $out "player_observe.log"
$mp4 = Join-Path $out "record_$Scenario.mp4"
$timeline = Join-Path $out "script_timeline.txt"
"" | Out-File $timeline -Encoding UTF8
$flag = Join-Path $out "start_audio.flag"
$wav = Join-Path $out "capture_audio.wav"
if (Test-Path $flag) { Remove-Item $flag -Force }
if (Test-Path $wav) { Remove-Item $wav -Force }
# 复位隔离测试注册表中的音量偏好（仅 _WLTest 测试键）
$prefKey = "HKCU:\Software\玉振翼工作室_WLTest\第十一日"
foreach ($n in @("vol_master", "vol_music", "vol_sfx", "audio.voice")) {
    $full = (Get-Item $prefKey -ErrorAction SilentlyContinue).GetValueNames() | Where-Object { $_ -like "${n}_h*" }
    if ($full) { Remove-ItemProperty -Path $prefKey -Name $full -ErrorAction SilentlyContinue }
}

$ffmpeg = (Get-Command ffmpeg).Source
$sw = [Diagnostics.Stopwatch]::new()
$recStarted = $false
$game = $null
$ff = $null

function Note([string]$msg) {
    $line = "{0,7:F2}s {1}" -f $sw.Elapsed.TotalSeconds, $msg
    $line | Out-File $timeline -Append -Encoding UTF8
    Write-Host $line
}
function Origin() {
    $r = New-Object WlNative+RECT
    [void][WlNative]::GetClientRect($game.MainWindowHandle, [ref]$r)
    $p = New-Object WlNative+POINT
    [void][WlNative]::ClientToScreen($game.MainWindowHandle, [ref]$p)
    return @{ X = $p.X; Y = $p.Y; W = $r.Right - $r.Left; H = $r.Bottom - $r.Top }
}
# 设计坐标 1920x1080 -> 客户区像素
function Px([double]$cx, [double]$cy) {
    $o = Origin
    $x = [int][Math]::Round($o.X + $cx * $o.W / 1920.0)
    $y = [int][Math]::Round($o.Y + $cy * $o.H / 1080.0)
    return @($x, $y)
}
function MoveTo([double]$cx, [double]$cy) {
    $p = Px $cx $cy
    [void][WlNative]::SetCursorPos($p[0], $p[1])
}
function ClickAt([double]$cx, [double]$cy, [string]$label) {
    MoveTo $cx $cy; Start-Sleep -Milliseconds 140
    $p = Px $cx $cy
    [WlNative]::mouse_event(0x0002, 0, 0, 0, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 70
    [WlNative]::mouse_event(0x0004, 0, 0, 0, [UIntPtr]::Zero)
    Note "click $label ($($p[0]),$($p[1]))"
}
function Drag([double]$x1, [double]$y1, [double]$x2, [double]$y2, [string]$label) {
    MoveTo $x1 $y1; Start-Sleep -Milliseconds 200
    [WlNative]::mouse_event(0x0002, 0, 0, 0, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 90
    for ($i = 1; $i -le 14; $i++) {
        $t = $i / 14.0
        MoveTo ($x1 + ($x2 - $x1) * $t) ($y1 + ($y2 - $y1) * $t)
        Start-Sleep -Milliseconds 35
    }
    Start-Sleep -Milliseconds 150
    [WlNative]::mouse_event(0x0004, 0, 0, 0, [UIntPtr]::Zero)
    Note "drag $label ($x1,$y1)->($x2,$y2)"
}
function Key([byte]$vk, [string]$name) {
    $scan = [byte]([WlNative]::MapVirtualKey($vk, 0) -band 0xFF)
    $ext = 0
    if ($vk -ge 0x25 -and $vk -le 0x28) { $ext = 1 }
    [WlNative]::keybd_event($vk, $scan, $ext, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 80
    [WlNative]::keybd_event($vk, $scan, $ext -bor 2, [UIntPtr]::Zero)
    Note "key $name scan=$scan ext=$ext"
}
$VK = @{ Left = 0x25; Up = 0x26; Right = 0x27; Down = 0x28; Esc = 0x1B; Enter = 0x0D }

try {
    $args = @(
        "-wlMode", "observe", "-wlState", $State, "-wlOut", $out, "-wlSaveDir", $saveDir,
        "-wlDuration", "$($RecordSeconds + 6)",
        "-screen-width", "1280", "-screen-height", "720", "-screen-fullscreen", "0",
        "-logFile", $plog
    )
    $game = Start-Process -FilePath $exe -ArgumentList $args -WorkingDirectory (Split-Path $exe) -PassThru
    $sw.Restart()
    for ($i = 0; $i -lt 120 -and $game.MainWindowHandle -eq 0; $i++) {
        Start-Sleep -Milliseconds 200
        $game.Refresh()
    }
    if ($game.MainWindowHandle -eq 0) { throw "game window not found" }
    [void][WlNative]::ShowWindow($game.MainWindowHandle, 5)
    [void][WlNative]::MoveWindow($game.MainWindowHandle, 100, 40, 1296, 767, $true)
    Start-Sleep -Milliseconds 400
    $o0 = Origin
    if ($o0.W -ne 1280 -or $o0.H -ne 720) {
        [void][WlNative]::MoveWindow($game.MainWindowHandle, 100, 40, 1296 + (1280 - $o0.W), 767 + (720 - $o0.H), $true)
        Start-Sleep -Milliseconds 400
    }
    [void][WlNative]::SetForegroundWindow($game.MainWindowHandle)
    Start-Sleep -Milliseconds 300
    $fg = [WlNative]::GetForegroundWindow()
    $o = Origin
    Note "window hwnd=$($game.MainWindowHandle) fg=$fg foregroundOk=$($fg -eq $game.MainWindowHandle) client=$($o.X),$($o.Y) $($o.W)x$($o.H)"
    if ($o.W -ne 1280 -or $o.H -ne 720) { throw "unexpected client size $($o.W)x$($o.H)" }

    MoveTo 960 700
    Start-Sleep -Milliseconds 600
    $ffArgs = @(
        "-y", "-hide_banner", "-loglevel", "warning",
        "-f", "gdigrab", "-framerate", "30", "-draw_mouse", "1",
        "-offset_x", "$($o.X)", "-offset_y", "$($o.Y)", "-video_size", "1280x720", "-i", "desktop",
        "-c:v", "libx264", "-preset", "veryfast", "-crf", "18", "-pix_fmt", "yuv420p",
        "-t", "$RecordSeconds", $mp4
    )
    $ff = Start-Process -FilePath $ffmpeg -ArgumentList $ffArgs -PassThru -WindowStyle Hidden
    $recStarted = $true
    Note "ffmpeg start pid=$($ff.Id) dur=${RecordSeconds}s (video only; audio from in-player listener tap)"
    Start-Sleep -Milliseconds 250
    Set-Content -Path $flag -Value "1" -Encoding ASCII
    Note "audio flag written"
    Start-Sleep -Milliseconds 950
    [void][WlNative]::SetForegroundWindow($game.MainWindowHandle)
    Note "scenario $Scenario begin (state=$State)"

    if ($Scenario -eq "audition") {
        # 先把音乐拖到 0：打开设置，拖动音乐滑块到最左，Esc 返回
        Start-Sleep -Milliseconds 2800
        ClickAt 960 961 "settings-button"
        Start-Sleep -Milliseconds 1500
        Drag 1112 445 700 445 "music-slider-to-zero"
        Start-Sleep -Milliseconds 900
        Key $VK.Esc "esc-settings"
        Start-Sleep -Milliseconds 1200
        # 悬停三连
        MoveTo 960 735; Start-Sleep -Milliseconds 900
        MoveTo 960 853; Start-Sleep -Milliseconds 900
        MoveTo 690 961; Start-Sleep -Milliseconds 800
        MoveTo 1300 500; Start-Sleep -Milliseconds 400
        # 玩法：点开 → 点“知道了”
        ClickAt 690 961 "help-button"
        Start-Sleep -Milliseconds 1500
        ClickAt 960 858 "help-done-pill"
        Start-Sleep -Milliseconds 900
        # 鸣谢：点开 → Esc
        ClickAt 1800 1044 "credits-button"
        Start-Sleep -Milliseconds 1400
        Key $VK.Esc "esc-credits"
        Start-Sleep -Milliseconds 900
        # 退出：点开确认 → 右选退出 → 回车
        ClickAt 1230 961 "quit-button"
        Start-Sleep -Milliseconds 1300
        Key $VK.Right "right-to-quit"
        Start-Sleep -Milliseconds 450
        Key $VK.Enter "enter-quit"
        Start-Sleep -Milliseconds 2600
    }
    else {
        # 静置 2.5s
        Start-Sleep -Milliseconds 2500
        # 慢悬停
        MoveTo 960 735; Start-Sleep -Milliseconds 1100
        MoveTo 960 853; Start-Sleep -Milliseconds 950
        MoveTo 690 961; Start-Sleep -Milliseconds 800
        # 快速扫过辅助行
        MoveTo 960 961; Start-Sleep -Milliseconds 35
        MoveTo 1230 961; Start-Sleep -Milliseconds 35
        MoveTo 690 961; Start-Sleep -Milliseconds 35
        MoveTo 960 961; Start-Sleep -Milliseconds 35
        MoveTo 1500 520; Start-Sleep -Milliseconds 350
        # 停留后移出：放音
        MoveTo 960 735; Start-Sleep -Milliseconds 850
        MoveTo 1500 520; Start-Sleep -Milliseconds 500
        # 设置：打开、键盘左移、下移、左移、鼠标拖音效、拖后键盘仍可用、Esc
        ClickAt 960 961 "settings-button"
        Start-Sleep -Milliseconds 1700
        Key $VK.Left "left-master"
        Start-Sleep -Milliseconds 180
        Key $VK.Left "left-master"
        Start-Sleep -Milliseconds 500
        Key $VK.Down "down-to-music"
        Start-Sleep -Milliseconds 250
        Key $VK.Left "left-music"
        Start-Sleep -Milliseconds 180
        Key $VK.Left "left-music"
        Start-Sleep -Milliseconds 500
        Drag 1224 550 1110 550 "sfx-slider-drag"
        Start-Sleep -Milliseconds 700
        Key $VK.Down "down-after-drag"
        Start-Sleep -Milliseconds 250
        Key $VK.Left "left-voice-after-drag"
        Start-Sleep -Milliseconds 600
        Key $VK.Esc "esc-settings"
        Start-Sleep -Milliseconds 1100
        # 覆盖询问：点新游戏 → Esc 取消
        ClickAt 960 853 "newgame-button"
        Start-Sleep -Milliseconds 1400
        Key $VK.Esc "esc-confirm-cancel"
        Start-Sleep -Milliseconds 900
        # 再次新游戏 → 右键到开始新游戏 → 回车进场
        ClickAt 960 853 "newgame-button"
        Start-Sleep -Milliseconds 1100
        Key $VK.Right "right-to-ok"
        Start-Sleep -Milliseconds 450
        Key $VK.Enter "enter-confirm-ok"
        Note "enter-confirm-ok recorded"
        Start-Sleep -Milliseconds 5200
    }
    Note "scenario done"
    if ($ff -ne $null) {
        try { $ff.WaitForExit(($RecordSeconds + 8) * 1000) | Out-Null } catch { }
    }
    for ($i = 0; $i -lt 40 -and -not $game.HasExited; $i++) { Start-Sleep -Milliseconds 250; $game.Refresh() }
    if (-not $game.HasExited) {
        if (-not $game.HasExited) { $game.CloseMainWindow() | Out-Null }
        Start-Sleep -Milliseconds 1500
        if (-not $game.HasExited) { $game.Kill() }
    }
    Note "game exited=$($game.HasExited)"
    if (Test-Path $wav) {
        $av = Join-Path $out "record_${Scenario}_av.mp4"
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
    [void][WlNative]::SetCursorPos(742, 496)
}
Get-ChildItem $out | Select-Object Name, Length | Format-Table -AutoSize | Out-String | Write-Host
