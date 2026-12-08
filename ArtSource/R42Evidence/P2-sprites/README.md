# R42 P2 — offline C9 sprites for the four buildings

Four existing R40 projected models, not remodelled. Blender 5.3.0 headless, Cycles, C9 materials
already inside `ArtSource/R40Blender/projected/*.blend`. Orthographic camera azimuth 45°,
elevation 30° (`RotX60 / RotZ45`), 500 px/world, 640x752 transparent canvas.

## Models and framing

| Building | Source blend | Source side | Scale to 0.8 | Ground anchor px | Pivot (Unity) |
| -- | -- | -- | -- | -- | -- |
| 平房 bungalow | `bungalow_projected.blend` | 4.05 | 0.19753 | 320, 750.10 | 0.5, 0.002525 |
| 高脚屋 hut | `hut_projected.blend` | 4.25 | 0.18824 | 320, 748.17 | 0.5, 0.005096 |
| 鱼店 shop | `shop_projected.blend` | 4.15 | 0.19277 | 320, 747.64 | 0.5, 0.005801 |
| 瞭望塔 tower | `tower_projected.blend` | 3.9 | 0.20513 | 320, 751.82 | 0.5, 0.000242 |

- The 0.8 footprint projects to **565.69 px** for all four (2% tolerance: 0 difference).
- Camera position is solved so the **front corner** of the footprint lands on the ground
  anchor; the ground anchor is also the Unity pivot. The lowest model vertex is at y=751,
  so the paving is not cropped. Tower top margin is 2 px; others 199–265 px.
- Color and normal alpha bboxes are identical for every building (`ArtSource/R42Sprites/validation.json`);
  AO differs by at most 1 px. No model edge touches the canvas side.

## Passes

`ArtSource/R42Sprites/<name>/`:

- `color.png` — existing C9 materials of the projected blend, emission, Standard view.
- `normal.png` — Unity tangent-space normal (R41 basis: R=RB, G=-FB, B=UB), same camera.
- `depth.png` — 16-bit, camera Z mapped near=1 / far=0; range in `anchors.json`.
- `ao.png` — Cycles `AmbientOcclusion` shader node, scene-wide, distance 0.3.
- `glass.png` — white emission on the `glass` material only (shop has no glass; it is an
  open stall, so its mask is empty).
- `shadow.png` — cast-shadow mask from a sun pass, black RGB + alpha, blurred; the raw
  sun pass is not committed.
- `silhouette.png` — color alpha as a white silhouette.
- `anchors.json` — footprint width, pivot, ground/window/animation anchors, depth range.

`ArtSource/R42Sprites/sheet.png` shows color / normal / AO / depth / glass / shadow for all four at full sprite scale.

## Unity integration

Independent URP 14.0.11 project (`_simshots/p1_urp14`, same project as P1):

- Color imported as Sprite, PPU 500, **custom pivot** from the table, FullRect, uncompressed,
  no mips; normal imported as NormalMap and attached as `_NormalMap` Secondary Texture.
- `Sprite-Lit-Default`, `IsometricSorter`, same world positions as the P1 scene.
- Window lights use the **glass anchors** (bungalow 3, hut 3, tower 3); shop has no glass and
  uses the existing `BuildingData` anchor (320, 503.84). Tower flag and bungalow smoke are
  independent animated sprites at the rendered anchors.
- The scene uses the P1 B lighting (Global Light 2D, sun sprite light, local point lights) and
  the P1 soft stretched shadows. The offline cast-shadow mask is provided but not used in the
  scene: its raw sun pass reads as a hard patch at this scale.
- Captured at 1920x1080, camera size 3.2, day 0.25/0.70/0.95: `unity/p2_*.png`.
- C comparison: R41 route (`R41Route.Enabled=True`, four `R41ThreeDVisual`) at the same camera
  and world positions: `unity/c_*.png`; side-by-side `unity/compare_*.png`.

## Observations (not art sign-off)

- Mean RGB at 0.25: P2 155.5/182.0/105.0 vs C 124.5/144.3/72.5. At 0.95: P2 59.7/80.3/60.4
  vs C 126.6/146.1/73.5. The P2 sprites respond to the Global Light 2D and window lights; the
  R41 route stays bright at 0.95.
- The P2 sprites read brighter and more pastel than the R41 3D buildings at the same camera;
  the visible buildings also sit slightly smaller than the C 3D versions. Both are review
  items, not a pass.
- The shop glass mask is empty and the tower has only 2 px of top margin; both are recorded
  rather than hidden.

## Reproduce

```bat
blender.exe -b --python Tools\blender_r42_sprite_pass.py -- bungalow hut shop tower
D:\software\Anaconda\python.exe Tools\r42_sprite_post.py
```

Copy `ArtSource/R42Sprites/<name>/{color,normal,shadow}.png` into
`_simshots/p1_urp14/Assets/P1/Resources/P1/Sprites/`, run `P2Setup.Import`, build the URP
player, and capture with `-p1sprites -p1size 3.2`.

C capture: `_simshots/r41_presentation.flag`, Play Mode, same four prefabs at the same world
positions, camera `(2.92,0.69,-10)`, size 3.2, `DayLighting.ProgressOverride` 0.25/0.70/0.95.

Real save SHA-256 before/after unchanged (`unity/save_sha256.txt`); the C session used the
editor's isolated save.

## Status

Awaiting user or external review. No claim that the watercolour or scale matches the R41 3D
buildings, and no replacement of the current in-game 2D sprites.
