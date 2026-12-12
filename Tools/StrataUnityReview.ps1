# Run from repository root. The isolated Play Mode run never touches the current editor session.
param(
    [string]$Unity = "D:/software/unity/2022.3.27f1c1/Editor/Unity.exe",
    [string]$Blender = "D:/software/Steam/steamapps/common/Blender/blender.exe",
    [switch]$Export,
    [string]$Output = (Join-Path $env:TEMP ("StrataReview_" + [guid]::NewGuid().ToString("N")))
)
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
if ($Export) {
    & $Blender -b "$root/ArtSource/Strata/Strata.blend" -t 6 --python-exit-code 1 -P "$root/Tools/StrataUnityExport.py"
    if ($LASTEXITCODE -ne 0) { throw "Blender export failed" }
}
if (Test-Path $Output) { throw "Use an unused review output directory" }
New-Item -ItemType Directory -Path "$Output/Assets","$Output/ProjectSettings","$Output/Packages" | Out-Null
$Output = (Resolve-Path $Output).Path
Copy-Item "$root/ArtSource/Strata/Fit/buildable.npy" "$Output/buildable.npy"
Copy-Item "$root/ProjectSettings/ProjectVersion.txt","$root/ProjectSettings/QualitySettings.asset" "$Output/ProjectSettings"
Copy-Item "$root/Assets/StrataShowcase","$root/Assets/StrataShowcase.meta" "$Output/Assets" -Recurse
Copy-Item "$root/Tools/StrataUnityBatch.cs.txt" "$Output/Assets/StrataShowcase/Editor/PreviewBatch.cs"
'{"dependencies":{"com.unity.modules.physics":"1.0.0","com.unity.modules.imgui":"1.0.0","com.unity.modules.audio":"1.0.0"}}' | Set-Content "$Output/Packages/manifest.json" -Encoding ascii
Write-Output "Verification directory $Output"
$process=Start-Process $Unity -ArgumentList "-batchmode -projectPath `"$Output`" -logFile `"$Output/check.log`" -executeMethod PreviewBatch.Run" -WindowStyle Hidden -PassThru
$process.WaitForExit()
if ($process.ExitCode -ne 0 -or (Select-String -Path "$Output/check.log" -Pattern "Shader error|error CS|Import Error|InvalidDataException")) {
    throw "Unity failed. Inspect $Output/check.log"
}
foreach ($shot in "unity","village","orbit","detail","game16") {
    if (!(Test-Path "$Output/$shot.png")) { throw "Missing $shot.png" }
}
Select-String -Path "$Output/check.log" -Pattern "CHECK True|HIT Terrace|GRID " | ForEach-Object { $_.Line }

