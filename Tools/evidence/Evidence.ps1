# Evidence.ps1 - real OS input/capture helpers for build acceptance. ASCII only.
$ErrorActionPreference = "Stop"

Add-Type -AssemblyName System.Drawing

Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public class EvWin {
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool BringWindowToTop(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
    [DllImport("kernel32.dll")] public static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] public static extern void SwitchToThisWindow(IntPtr hWnd, bool fAltTab);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int X, int Y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint dwFlags, uint dx, uint dy, int dwData, UIntPtr dwExtraInfo);
    [DllImport("user32.dll")] public static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);
    [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr hWnd, out RECT lpRect);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);
    [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr hWnd, ref POINT lpPoint);
}
"@
[EvWin]::SetProcessDPIAware() | Out-Null

$script:AudioDevice = [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String("56uL5L2T5aOw5re36Z+zIChSZWFsdGVrKFIpIEF1ZGlvKQ=="))

function Get-GameProcess {
    Get-Process | Where-Object { $_.MainWindowHandle -ne 0 -and $_.Path -like "*\Builds\Windows\*" } |
        Sort-Object StartTime -Descending | Select-Object -First 1
}

function Focus-Game {
    $p = Get-GameProcess
    if (-not $p) { throw "game window not found" }
    $h = $p.MainWindowHandle
    $fg = [EvWin]::GetForegroundWindow()
    if ($fg -eq $h) { return $p }
    [uint32]$fgPid = 0
    $fgThread = [EvWin]::GetWindowThreadProcessId($fg, [ref]$fgPid)
    $self = [EvWin]::GetCurrentThreadId()
    if ($fgThread -ne 0) { [EvWin]::AttachThreadInput($self, $fgThread, $true) | Out-Null }
    [EvWin]::ShowWindow($h, 9) | Out-Null
    [EvWin]::BringWindowToTop($h) | Out-Null
    [EvWin]::SetForegroundWindow($h) | Out-Null
    [EvWin]::SwitchToThisWindow($h, $true)
    if ($fgThread -ne 0) { [EvWin]::AttachThreadInput($self, $fgThread, $false) | Out-Null }
    Start-Sleep -Milliseconds 400
    $now = [EvWin]::GetForegroundWindow()
    if ($now -ne $h) { Write-Warning "foreground is not the game (fg=$now game=$h)" }
    return $p
}

function Get-ClientRectScreen {
    $p = Get-GameProcess
    if (-not $p) { throw "game window not found" }
    $r = New-Object -TypeName 'EvWin+RECT'
    [EvWin]::GetClientRect($p.MainWindowHandle, [ref]$r) | Out-Null
    $pt = New-Object -TypeName 'EvWin+POINT'
    [EvWin]::ClientToScreen($p.MainWindowHandle, [ref]$pt) | Out-Null
    [pscustomobject]@{ X = $pt.X; Y = $pt.Y; W = $r.Right - $r.Left; H = $r.Bottom - $r.Top; Handle = $p.MainWindowHandle }
}

function Move-Mouse([int]$x, [int]$y) {
    $c = Get-ClientRectScreen
    [EvWin]::SetCursorPos($c.X + $x, $c.Y + $y) | Out-Null
}

function Click-Mouse([int]$x, [int]$y, [int]$holdMs = 60) {
    Move-Mouse $x $y
    Start-Sleep -Milliseconds 90
    [EvWin]::mouse_event(0x0002, 0, 0, 0, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds $holdMs
    [EvWin]::mouse_event(0x0004, 0, 0, 0, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 90
}

function Scroll-Mouse([int]$notches) {
    [EvWin]::mouse_event(0x0800, 0, 0, $notches * 120, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 120
}

function Key-Press([int]$vk) {
    [EvWin]::keybd_event([byte]$vk, 0, 0, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 50
    [EvWin]::keybd_event([byte]$vk, 0, 2, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 80
}

function Save-Shot([string]$pathWithExt) {
    $path = [IO.Path]::ChangeExtension($pathWithExt, ".png")
    $c = Get-ClientRectScreen
    $bmp = New-Object Drawing.Bitmap $c.W, $c.H
    $g = [Drawing.Graphics]::FromImage($bmp)
    $g.CopyFromScreen($c.X, $c.Y, 0, 0, $bmp.Size)
    $dir = Split-Path -Parent $path
    if ($dir -and -not (Test-Path $dir)) { New-Item -ItemType Directory -Path $dir -Force | Out-Null }
    $bmp.Save($path, [Drawing.Imaging.ImageFormat]::Png)
    $g.Dispose(); $bmp.Dispose()
    return $path
}

function Start-Recording([string]$mkvPath) {
    $dir = Split-Path -Parent $mkvPath
    if ($dir -and -not (Test-Path $dir)) { New-Item -ItemType Directory -Path $dir -Force | Out-Null }
    $log = [IO.Path]::ChangeExtension($mkvPath, ".ffmpeg.log")
    $argList = @(
        "-hide_banner", "-y", "-f", "gdigrab", "-framerate", "30", "-i", "desktop",
        "-f", "dshow", "-i", "`"audio=$script:AudioDevice`"",
        "-c:v", "libx264", "-preset", "veryfast", "-crf", "18", "-pix_fmt", "yuv420p",
        "-c:a", "aac", "-b:a", "192k", $mkvPath
    )
    $p = Start-Process -FilePath "ffmpeg" -ArgumentList $argList -PassThru -WindowStyle Hidden -RedirectStandardError $log
    Start-Sleep -Milliseconds 900
    if ($p.HasExited) { throw "ffmpeg exited early, see $log" }
    $state = [pscustomobject]@{ pid = $p.Id; start = (Get-Date).ToString("o"); mkv = $mkvPath }
    $stateFile = "$mkvPath.rec.json"
    $state | ConvertTo-Json -Compress | Set-Content -Path $stateFile -Encoding UTF8
    Write-Output "recording=$mkvPath pid=$($p.Id) state=$stateFile"
}

function Stop-Recording([string]$mkvPath) {
    $stateFile = "$mkvPath.rec.json"
    if (-not (Test-Path $stateFile)) { throw "rec state not found: $stateFile" }
    $state = Get-Content $stateFile -Raw | ConvertFrom-Json
    $p = Get-Process -Id $state.pid -ErrorAction SilentlyContinue
    if ($p) { Stop-Process -Id $state.pid -Force; Start-Sleep -Milliseconds 700 }
    Write-Output "recording_stopped=$($state.pid)"
}

function Get-RecOffset([string]$mkvPath) {
    $stateFile = "$mkvPath.rec.json"
    if (-not (Test-Path $stateFile)) { return $null }
    $state = Get-Content $stateFile -Raw | ConvertFrom-Json
    $start = [datetime]::Parse($state.start)
    $raw = ((Get-Date) - $start).TotalSeconds
    # ffmpeg starts writing ~0.9s after launch
    return [math]::Round([math]::Max(0, $raw - 0.9), 1)
}

function Remux-Recording([string]$mkvPath, [string]$mp4Path) {
    & ffmpeg -hide_banner -y -i $mkvPath -c copy -movflags +faststart $mp4Path
    if ($LASTEXITCODE -ne 0) { throw "remux failed: $mkvPath" }
    Write-Output "mp4=$mp4Path"
}

function Start-Game([string]$exe, [string]$saveDir, [int]$width = 1920, [int]$height = 1080) {
    if (-not (Test-Path $saveDir)) { New-Item -ItemType Directory -Path $saveDir -Force | Out-Null }
    $argList = @(
        "-screen-width", "$width", "-screen-height", "$height",
        "-screen-fullscreen", "0", "-popupwindow",
        "-savedir", "`"$saveDir`""
    )
    Start-Process -FilePath $exe -ArgumentList $argList | Out-Null
    $deadline = (Get-Date).AddSeconds(40)
    while ((Get-Date) -lt $deadline) {
        Start-Sleep -Milliseconds 500
        if (Get-GameProcess) { Start-Sleep -Milliseconds 1200; return }
    }
    throw "game did not open a window"
}

function Stop-Game {
    $p = Get-GameProcess
    if ($p) { Stop-Process -Id $p.Id -Force }
}

function Write-Item([string]$dir, [string]$id, [string]$note, [string]$mkvPath = "") {
    if (-not (Test-Path $dir)) { New-Item -ItemType Directory -Path $dir -Force | Out-Null }
    $offset = $null
    if ($mkvPath) { $offset = Get-RecOffset $mkvPath }
    $entry = [pscustomobject]@{ id = $id; time = (Get-Date).ToString("yyyy-MM-dd HH:mm:ss"); videoOffsetSec = $offset; note = $note }
    $json = $entry | ConvertTo-Json -Compress
    Add-Content -Path (Join-Path $dir "items.jsonl") -Value $json -Encoding UTF8
    Write-Output $json
}
