# Downloads preview images and re-encodes to <=150KB JPEG.
param([int]$MaxBytes = 150000)

Add-Type -AssemblyName System.Drawing
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
$ErrorActionPreference = 'Stop'

$base = Split-Path -Parent $PSScriptRoot
$thumbDir = Join-Path $base 'thumbs'
if (-not (Test-Path $thumbDir)) { New-Item -ItemType Directory -Force -Path $thumbDir | Out-Null }

$items = @(
  @{ s = '6173_stratified_cliffs_1'; u = 'https://media.fab.com/image_previews/gallery_images/040346a5-720c-4113-9dee-e4b8f1b4d2a0/ce8bf492-7535-47fb-b817-6a8b8384d779.jpg' },
  @{ s = '6173_stratified_cliffs_2'; u = 'https://media.fab.com/image_previews/gallery_images/88e8d197-146b-4ec4-9a1d-e3025762c1e4/f6a4870c-4df6-4e05-a84b-3c1ae20cbb9b.jpg' },
  @{ s = 'vampawn_cliff_pack_1'; u = 'https://media.fab.com/image_previews/gallery_images/e00a95b8-84e8-4e4b-9d83-3ec3be579795/5950f930-95c9-4327-a356-20c446f8f379.jpg' },
  @{ s = 'vampawn_cliff_pack_2'; u = 'https://media.fab.com/image_previews/gallery_images/5c071285-76f1-4987-a9fb-ef9faa6feff3/35c5efe5-7a28-4a5c-a7dd-cc4699df649b.jpg' },
  @{ s = 'fns_rocky_cliffs_modular_1'; u = 'https://media.fab.com/image_previews/gallery_images/04e05de3-5ad5-40cf-9ef0-a316af87792d/ffe0fcf3-7707-44e9-bd39-31b374bea08c.jpg' },
  @{ s = 'fns_rocky_cliffs_modular_2'; u = 'https://media.fab.com/image_previews/gallery_images/dcf8f113-f72b-42e4-ab77-84c17bf07178/d9102c08-49f0-4b8c-a67f-aa103e7144d9.jpg' },
  @{ s = 'rvdesign_cliff_h_1'; u = 'https://media.fab.com/image_previews/gallery_images/5e579715-668d-4e30-933f-c53df1f919f3/2fb4e265-e6c1-46a8-bc28-6d7a30f1a7d6.jpg' },
  @{ s = 'rvdesign_cliff_h_2'; u = 'https://media.fab.com/image_previews/gallery_images/0b1321d8-a0a4-4905-ba62-971047066bf3/7944b102-81b6-450b-b019-b8d20e58e2ce.jpg' },
  @{ s = 'highpoly_forehead_realistic_cliffs_1'; u = 'https://assetstorev1-prd-cdn.unity3d.com/key-image/899acd8e-accc-490b-9f97-d5ba38715813.jpg' },
  @{ s = 'lucidstorm_wall_builder_1'; u = 'https://assetstorev1-prd-cdn.unity3d.com/key-image/25d7ed30-9f8d-4d93-b2b7-fa01191cac8b.jpg' }
)

function Save-JpegUnderLimit {
  param([byte[]]$Bytes, [string]$OutPath, [int]$Limit)
  $ms = New-Object System.IO.MemoryStream(, $Bytes)
  $img = [System.Drawing.Image]::FromStream($ms)
  $w0 = $img.Width; $h0 = $img.Height
  $scale = 1.0
  if ([Math]::Max($w0, $h0) -gt 1400) { $scale = 1400.0 / [Math]::Max($w0, $h0) }
  $jpegCodec = [System.Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() | Where-Object { $_.MimeType -eq 'image/jpeg' }
  $result = $null
  for ($attempt = 0; $attempt -lt 10; $attempt++) {
    $w = [int][Math]::Max(1, ($w0 * $scale))
    $h = [int][Math]::Max(1, ($h0 * $scale))
    $bmp = New-Object System.Drawing.Bitmap($w, $h)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.DrawImage($img, 0, 0, $w, $h)
    $encParams = New-Object System.Drawing.Imaging.EncoderParameters(1)
    $encParams.Param[0] = New-Object System.Drawing.Imaging.EncoderParameter([System.Drawing.Imaging.Encoder]::Quality, [long]82)
    $outMs = New-Object System.IO.MemoryStream
    $bmp.Save($outMs, $jpegCodec, $encParams)
    $g.Dispose(); $bmp.Dispose()
    if ($outMs.Length -le $Limit) {
      [System.IO.File]::WriteAllBytes($OutPath, $outMs.ToArray())
      $result = @{ bytes = $outMs.Length; w = $w; h = $h }
      $outMs.Dispose(); break
    }
    $outMs.Dispose()
    $scale = $scale * 0.8
  }
  $img.Dispose(); $ms.Dispose()
  return $result
}

$wc = New-Object System.Net.WebClient
foreach ($it in $items) {
  $out = Join-Path $thumbDir ($it.s + '.jpg')
  try {
    $bytes = $wc.DownloadData($it.u)
    if ($bytes.Length -le $MaxBytes) {
      [System.IO.File]::WriteAllBytes($out, $bytes)
      Write-Output ("{0} {1} bytes direct" -f $it.s, $bytes.Length)
    } else {
      $r = Save-JpegUnderLimit -Bytes $bytes -OutPath $out -Limit $MaxBytes
      if ($null -eq $r) { Write-Output ("{0} FAILED to compress under limit" -f $it.s) }
      else { Write-Output ("{0} {1} bytes {2}x{3}" -f $it.s, $r.bytes, $r.w, $r.h) }
    }
  } catch {
    Write-Output ("{0} ERROR {1}" -f $it.s, $_.Exception.Message)
  }
}
