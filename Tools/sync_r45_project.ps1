# Sync R45 experiment sources between the local Unity project and the tracked mirror.
param([switch]$Restore)
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$proj = Join-Path $root "_simshots\r45_urp3d"
$mirror = Join-Path $root "ArtSource\R45Project"
$dirs = @("Editor", "Shaders", "Scripts", "Scenes", "Materials", "Settings", "Resources")

function Copy-Tree([string]$src, [string]$dst) {
    New-Item -ItemType Directory -Force -Path $dst | Out-Null
    Copy-Item (Join-Path $src "*") $dst -Recurse -Force
}

if ($Restore) {
    foreach ($d in $dirs) {
        $src = Join-Path $mirror "Assets\$d"
        if (Test-Path $src) { Copy-Tree $src (Join-Path $proj "Assets\R45\$d") }
    }
    Copy-Item (Join-Path $mirror "manifest.json") (Join-Path $proj "Packages\manifest.json") -Force
    "restored mirror -> project"
} else {
    foreach ($d in $dirs) {
        $src = Join-Path $proj "Assets\R45\$d"
        if (Test-Path $src) { Copy-Tree $src (Join-Path $mirror "Assets\$d") }
    }
    Copy-Item (Join-Path $proj "Packages\manifest.json") (Join-Path $mirror "manifest.json") -Force
    Copy-Item (Join-Path $proj "ProjectSettings\ProjectVersion.txt") (Join-Path $mirror "ProjectVersion.txt") -Force
    "synced project -> mirror"
}
