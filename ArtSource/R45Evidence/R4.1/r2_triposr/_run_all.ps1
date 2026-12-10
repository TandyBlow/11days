param(
    [string]$Python = "D:\others\TapTapGameJam\11days_2\ArtSource\R45R\env_triposr\Scripts\python.exe",
    [string]$Repo = "D:\others\TapTapGameJam\11days_2\ArtSource\R45R\vendor\triposr",
    [string]$Base = "D:\others\TapTapGameJam\11days_2\ArtSource\R45Evidence\R4.1\r2_triposr"
)

$prep = Join-Path $Base "inputs_prep"
$logDir = Join-Path $Base "_logs"
New-Item -ItemType Directory -Force -Path $logDir | Out-Null

$runs = @(
    @{ name = "rockA_cutout";  image = (Join-Path $prep "rockA_cutout.png") },
    @{ name = "rockA_repaint"; image = (Join-Path $prep "rockA_repaint.png") },
    @{ name = "rockA_photo";   image = (Join-Path $prep "rockA_photo.png") },
    @{ name = "rockB_cutout";  image = (Join-Path $prep "rockB_cutout.png") },
    @{ name = "rockB_repaint"; image = (Join-Path $prep "rockB_repaint.png") },
    @{ name = "rockB_photo";   image = (Join-Path $prep "rockB_photo.png") }
)

try {
    $r = Invoke-WebRequest -Uri "http://127.0.0.1:8188/free" -Method Post -ContentType "application/json" -Body '{"unload_models":true,"free_memory":true}' -UseBasicParsing -TimeoutSec 20
    Write-Output ("comfy_free_status=" + $r.StatusCode)
} catch {
    Write-Output ("comfy_free_err=" + $_.Exception.Message)
}
Start-Sleep -Seconds 2
$gpuBase = [int]((& nvidia-smi --query-gpu=memory.used --format=csv,noheader,nounits | Select-Object -First 1).Trim())
Write-Output ("gpu_baseline_mib=" + $gpuBase)

$results = New-Object System.Collections.ArrayList
foreach ($run in $runs) {
    $name = $run.name
    $image = $run.image
    $obj = Join-Path $Base ($name + ".obj")
    $stdoutPath = Join-Path $logDir ($name + "_stdout.txt")
    $stderrPath = Join-Path $logDir ($name + "_stderr.txt")
    $vramPath = Join-Path $logDir ($name + "_vram.csv")
    $mcRes = 256
    $chunk = 100000
    $attempt = 1
    $exitCode = -1
    $wall = 0.0
    $maxGpu = 0
    while ($true) {
        $sw = [System.Diagnostics.Stopwatch]::StartNew()
        $proc = Start-Process -FilePath $Python -ArgumentList @("infer_custom.py", $image, $obj, "--mc-res", $mcRes, "--chunk", $chunk) -WorkingDirectory $Repo -RedirectStandardOutput $stdoutPath -RedirectStandardError $stderrPath -PassThru -NoNewWindow
        $samples = New-Object System.Collections.ArrayList
        while (-not $proc.HasExited) {
            $gpu = 0
            try {
                $gpu = [int]((& nvidia-smi --query-gpu=memory.used --format=csv,noheader,nounits | Select-Object -First 1).Trim())
            } catch {}
            [void]$samples.Add([pscustomobject]@{ t_s = [math]::Round($sw.Elapsed.TotalSeconds, 1); gpu_used_mib = $gpu })
            Start-Sleep -Milliseconds 300
        }
        $sw.Stop()
        $proc.WaitForExit()
        $samples | Export-Csv -Path $vramPath -NoTypeInformation
        $maxGpu = ($samples | Measure-Object -Property gpu_used_mib -Maximum).Maximum
        if ($null -eq $maxGpu) { $maxGpu = 0 }
        $exitCode = $proc.ExitCode
        $wall = [math]::Round($sw.Elapsed.TotalSeconds, 2)
        $stdoutText = [string](Get-Content $stdoutPath -Raw -ErrorAction SilentlyContinue)
        $stderrText = [string](Get-Content $stderrPath -Raw -ErrorAction SilentlyContinue)
        $oom = ($stdoutText + "`n" + $stderrText) -match "out of memory|OutOfMemory|CUDA error"
        Write-Output ("[" + $name + "] attempt=" + $attempt + " exit=" + $exitCode + " wall_s=" + $wall + " gpu_max_mib=" + $maxGpu + " oom=" + $oom)
        if ($exitCode -ne 0 -and $attempt -eq 1 -and $oom) {
            $mcRes = 192
            $chunk = 40000
            $attempt = 2
            continue
        }
        break
    }
    $faces = ""
    $verts = ""
    $modelS = ""
    $mcS = ""
    $torchPeak = ""
    $m = [regex]::Match($stdoutText, "faces=(\d+) verts=(\d+)")
    if ($m.Success) { $faces = [int]$m.Groups[1].Value; $verts = [int]$m.Groups[2].Value }
    $m = [regex]::Match($stdoutText, "model_s=([\d.]+) mc_s=([\d.]+)")
    if ($m.Success) { $modelS = [double]$m.Groups[1].Value; $mcS = [double]$m.Groups[2].Value }
    $m = [regex]::Match($stdoutText, "torch_peak_vram_gb=([\d.]+)")
    if ($m.Success) { $torchPeak = [double]$m.Groups[1].Value }
    $objBytes = 0
    if (Test-Path $obj) { $objBytes = (Get-Item $obj).Length }
    [void]$results.Add([pscustomobject]@{
        name = $name
        image = $image
        obj = $obj
        exit_code = $exitCode
        mc_res = $mcRes
        chunk = $chunk
        wall_s = $wall
        gpu_base_mib = $gpuBase
        gpu_max_mib = $maxGpu
        gpu_peak_delta_mib = ($maxGpu - $gpuBase)
        faces = $faces
        verts = $verts
        model_s = $modelS
        mc_s = $mcS
        torch_peak_gb = $torchPeak
        obj_bytes = $objBytes
    })
}

$results | Export-Csv -Path (Join-Path $logDir "runs.csv") -NoTypeInformation
$results | Format-Table name, exit_code, faces, wall_s, gpu_max_mib, gpu_peak_delta_mib, torch_peak_gb, model_s, mc_s, obj_bytes -AutoSize | Out-String -Width 240
