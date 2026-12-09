# Fetch the Quaternius stylized trees used by R45 A5/B.
# Assets: Quaternius Ultimate Stylized Nature (CC0); mirror packaging MIT (c) 2025 Walter H. Palladino.
# Mirror commit: d36a06461359a8e60039e17b95d50bedc96c1edc
param([string]$RepoRoot = (Split-Path -Parent $PSScriptRoot))
$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Drawing
$base = "https://raw.githubusercontent.com/walterpalladino/godot-quaternius-ultimate-stylized-nature/d36a06461359a8e60039e17b95d50bedc96c1edc"
$src = Join-Path $RepoRoot "_simshots\r45_trees_quaternius"
$dst = Join-Path $RepoRoot "_simshots\r45_urp3d\Assets\R45\Content\Trees"
New-Item -ItemType Directory -Force -Path $src, $dst | Out-Null

$fbx = @("NormalTree_1", "NormalTree_2", "NormalTree_3", "BirchTree_1", "MapleTree_1", "Bush_Large", "Rock_1")
$tex = @("NormalTree_Bark", "NormalTree_Bark_Normal", "BirchTree_Bark", "MapleTree_Bark")
$small = @("NormalTree_Leaves", "BirchTree_Leaves", "MapleTree_Leaves", "Leaves_BW")

foreach ($n in $fbx) {
    Invoke-WebRequest "$base/ultimate-stylized-nature/sources/FBX/$n.fbx" -OutFile (Join-Path $src "$n.fbx") -UseBasicParsing
}
foreach ($n in $tex) {
    Invoke-WebRequest "$base/ultimate-stylized-nature/sources/Textures/$n.png" -OutFile (Join-Path $src "$n.png") -UseBasicParsing
}
foreach ($n in $small) {
    Invoke-WebRequest "$base/ultimate-stylized-nature/sources/Textures/$n.png" -OutFile (Join-Path $src "$n.png") -UseBasicParsing
}
Invoke-WebRequest "$base/LICENSE" -OutFile (Join-Path $src "LICENSE") -UseBasicParsing

function Resize-Png([string]$s, [string]$d, [int]$size) {
    $img = [System.Drawing.Image]::FromFile($s)
    $bmp = New-Object System.Drawing.Bitmap($size, $size)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.DrawImage($img, 0, 0, $size, $size)
    $bmp.Save($d, [System.Drawing.Imaging.ImageFormat]::Png)
    $g.Dispose(); $bmp.Dispose(); $img.Dispose()
}

foreach ($n in $tex) {
    Resize-Png (Join-Path $src "$n.png") (Join-Path $dst "${n}_1k.png") 1024
}
foreach ($n in $small) { Copy-Item (Join-Path $src "$n.png") (Join-Path $dst "$n.png") -Force }
foreach ($n in $fbx) { Copy-Item (Join-Path $src "$n.fbx") (Join-Path $dst "$n.fbx") -Force }
"trees fetched -> $dst"
