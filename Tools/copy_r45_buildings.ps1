# Copy the merged R40 building prefabs/meshes used by R45-B into the experiment project.
param([string]$RepoRoot = (Split-Path -Parent $PSScriptRoot))
$ErrorActionPreference = "Stop"
$src = Join-Path $RepoRoot "Assets\Resources\R40Npr\merged"
$dst = Join-Path $RepoRoot "_simshots\r45_urp3d\Assets\R45\Content\Buildings\Merged"
New-Item -ItemType Directory -Force -Path $dst | Out-Null

$names = @("bungalow", "hut", "shop", "tower")
$suffixes = @("_merged.prefab", "_paint.asset", "_glass.asset", "_flag.asset")
foreach ($n in $names) {
    foreach ($s in $suffixes) {
        $f = Join-Path $src ($n + $s)
        if (-not (Test-Path $f)) { continue }
        Copy-Item $f $dst -Force
        if (Test-Path ($f + ".meta")) { Copy-Item ($f + ".meta") $dst -Force }
    }
}
"buildings copied -> $dst"
