param(
    [string]$Python,
    [string]$Repo,
    [string]$Image = "D:\others\TapTapGameJam\11days_2\ArtSource\R45Evidence\R4.1\crops\rockA_topright_3x.png",
    [string]$Out = "D:\others\TapTapGameJam\11days_2\ArtSource\R45Evidence\R4.1\r2_triposr\_smoke_rockA.obj",
    [int]$McRes = 256,
    [int]$Chunk = 100000
)

$logDir = Split-Path $Out
$stdout = Join-Path $logDir "_smoke_stdout.txt"
$stderr = Join-Path $logDir "_smoke_stderr.txt"
$samplesCsv = Join-Path $logDir "_smoke_vram_samples.csv"

$sw = [System.Diagnostics.Stopwatch]::StartNew()
$proc = Start-Process -FilePath $Python `
    -ArgumentList @("infer_custom.py", $Image, $Out, "--mc-res", $McRes, "--chunk", $Chunk) `
    -WorkingDirectory $Repo -RedirectStandardOutput $stdout -RedirectStandardError $stderr `
    -PassThru -NoNewWindow
$childPid = $proc.Id

$samples = New-Object System.Collections.ArrayList
while (-not $proc.HasExited) {
    $gpu = 0
    try {
        $g = & nvidia-smi --query-gpu=memory.used --format=csv,noheader,nounits
        $gpu = [int](($g | Select-Object -First 1).Trim())
    } catch {}
    $procMem = 0
    try {
        $rows = & nvidia-smi --query-compute-apps=pid,used_memory --format=csv,noheader,nounits
        foreach ($row in $rows) {
            $parts = $row -split ","
            if ($parts.Count -ge 2 -and [int]$parts[0].Trim() -eq $childPid) {
                $procMem = [int]$parts[1].Trim()
            }
        }
    } catch {}
    [void]$samples.Add([pscustomobject]@{
        t_s = [math]::Round($sw.Elapsed.TotalSeconds, 1)
        gpu_used_mib = $gpu
        proc_used_mib = $procMem
    })
    Start-Sleep -Milliseconds 300
}
$sw.Stop()
$proc.WaitForExit()
$samples | Export-Csv -Path $samplesCsv -NoTypeInformation

$maxGpu = ($samples | Measure-Object -Property gpu_used_mib -Maximum).Maximum
$maxProc = ($samples | Measure-Object -Property proc_used_mib -Maximum).Maximum
Write-Output ("exit_code=" + $proc.ExitCode)
Write-Output ("wall_s=" + [math]::Round($sw.Elapsed.TotalSeconds, 2))
Write-Output ("nvidia_smi_gpu_max_mib=" + $maxGpu)
Write-Output ("nvidia_smi_proc_max_mib=" + $maxProc)
