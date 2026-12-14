# R52 Phase-1 evidence — island geometry, grid registration, concept alignment

Read-only audit at `experiment/town-watercolor-r52` (`c80b8c4`). Machine-readable twin: `grid_registration.json` (all numbers, polygons, transforms). Images in this folder: `reg_01_vs_hand.png`, `reg_01_vs_hand_crop.png`, `diff_01_02.png`, `concept01_grass_mask.png`, `concept01_grid_overlay.png`, `concept01_plans_overlay.png`.

## 1. Island, grid and BuildableArea (from `SampleScene.unity`)

- `BuildManager`: 100 x 130 cells, cellSize 0.2, gridOrigin (-4, -12.4, 0), rotation Z 45 deg (quat 0.38268346 / 0.9238795), under `GridProjection` localScale (1, 0.5, 1), 13000 cells.
- World-space cell axes: u = (0.141421, 0.070711), v = (-0.141421, 0.070711) -> each cell projects to a **2:1 diamond of 0.282843 x 0.141421 world units** (area 0.02). Grid origin world (5.9397, -5.7983); full-grid corners world (5.940,-5.798), (20.082,1.273), (-12.445,3.394), (1.697,10.465).
- `MyBuildableArea`: root-level GO (identity transform), 33 world points. World bbox x [-4.643, 10.944], y [-5.782, 7.260] = **15.59 x 13.04 world units**, polygon area **106.89 world^2 = 5344.7 cell-equivalents**.
- `island_draw_1`: world (2.92, 0.69), scale 1, sprite = `island_hand.png` (guid bc02cc7d..., 2738x2370, pivot centre, PPU 100) -> **27.38 x 23.70 world units**, world rect x [-10.77, 16.61], y [-11.16, 12.54]. `m_Size`/BoxCollider (15.36 x 14.76) are stale legacy values. `IslandStyleR21` reassigns the same sprite. HD `island_A3_x4plus_2x.png` is PPU 200 (same world footprint). Runtime sorting: island layer 1 order 0; ocean backdrop order -20, shadow -19, foam -17/-16.
- **Buildable cells (InitializeGrid test) = 5065 / 13000 = 38.96%** (covered area 101.30 world^2 = 94.8% of polygon area). Cross-check vs `_simshots/town/layouts/grid_cells_1280x720.txt`: 0 mismatched cells, max world delta 0.0005, max screen delta 0.05 px. Grid index ranges: x 0..85, y 6..99. Cell centres world bbox x [-4.525, 10.889], y [-5.303, 7.212].
- Polygon screen bbox:
  - 1280x720, cam (0.55, 0.35), ortho 4.4 (grid_cells file params): x 215.2..1490.5, y -205.4..861.7 -> **82.0% of buildable cells on screen** (right/top cut off).
  - 1920x1080, cam (0.55, 0.35), ortho 4.4: x 322.7..2235.7, y -308.1..1292.5 -> 82.0% visible.
  - Same ortho, cam at buildable bounds centre (3.15, 0.74) (CameraController auto-fit centre): 90.6% visible; ortho >= **6.52** needed to frame the whole buildable polygon vertically at 16:9. Camera zoom range 1..20, gameplay ortho default 4.4.

## 2. Concept 01 registered to island_hand

- Fitted similarity (land-mask chamfer + IoU): `p_hand_half = s*R(theta)*p_c01 + t` with **s = 0.98545, theta = -0.531 deg, t = (18.99, 26.51) px** on the 1369x1185 half-res hand canvas; equivalently on island_hand full res: **s = 1.9709, theta = -0.531 deg, t = (37.98, 53.02) px**. 1 c01 px = **0.019709 world units** (50.74 c01 px / world unit).
- **Residual IoU = 0.9478** (inter/hand 96.9%, inter/01 97.8%). Boundary distance (island_hand full px): median 0, p90 27.4 px (0.27 world = 1.4 cell widths). Controls: IoU-refined 0.9481; no-rotation isotropic 0.9472; naive frame rescale 0.9308; mirrored 0.8081; edge-ECC best 0.9327 (theta +0.26..-0.93 deg, no flip). Transform still holds for the 2x HD sprite (same world footprint).
- Verdict: **concept 01 is a repaint/regeneration of the same composition as island_hand** — identical silhouette, cliff masses, meadow, lower-left beach, front rock, framing; not a pixel copy (cliff internals and foliage redrawn, ~0.5 deg / ~2% transform). Overlay panels: `reg_01_vs_hand.png` (2x2: hand on sea / warped 01 // 50% blend / edge diff red=hand cyan=01), `reg_01_vs_hand_crop.png` (full-res crop of upper-left cliffs + meadow edge).

## 3. Concept 01 vs concept 02 (`diff_01_02.png`)

- Not the same pixel base: max-channel diff >10 on 82.1% of pixels, >15 on 68.1%, >25 on 50.8%. Sea: mean abs diff 19.0, 51.6% >15, RGB corr 0.55-0.75 (waves re-drawn; low-freq colour layout preserved, sigma-18 diff mean 17.1). Non-grass land (cliffs/bush/beach/rocks): mean 40.0, 90.8% >15. Meadow: mean 59.6, 99.7% >15 (replaced by town). bbox of changes = whole frame (0..1346, 0..1166).
- Land masks: IoU 0.892; **02 land = 01 land + 71,724 px (4.6% of frame = 27.9 world^2 = 1,393 cell-equiv)**, removed only 766 px (91% within 4 px of 02 land). 02 keeps 01's coastline and reclaims land on the east / lower-right / southern coast (harbor, dock+boat, beach-side houses, left-ledge windmill/house).
- 02 town footprint estimate: strong-changed meadow 260,801 px + added land 71,724 px = 332,525 px = **129.2 world^2 ~ 6,458 cell-equiv** vs concept-01 meadow 106.4 world^2 (5,292). Conclusion: 02 shares 01's composition and coastline, not its pixels; 02-level density needs ~20% more buildable land than 01's meadow.

## 4. Concept-01 grass and current grid

- Grass mask (`concept01_grass_mask.png`): 274,011 px = 17.43% of frame = **106.4 world^2 = 5,292 cell-equiv**. bbox px x 275..1162, y 265..905; centroid (708, 599) -> world (3.67, 0.34); extremes left (275,618), right (1162,560), top (711,265), bottom (746,905). World bbox x [-4.86, 12.61], y [-5.69, 6.92]. Polygon: 60-pt simplified (plus full 2469-pt contour) in `concept01_grass_polygon.json` (px + world).
- Meadow hull edge slopes: +0.67 (NE), -0.86 (NW), +0.57 (SW), -0.85 (SE) — a **steeper diamond than the 2:1 grid lattice (+-0.5)**.
- Mapping the 100x130 grid onto concept 01 (`concept01_grid_overlay.png`): full-grid corners land at c01 (820,911), (1541,559), (-108,436), (612,84); current buildable polygon c01 bbox x 286..1077, y 248..910.
- Mismatch: **5064 / 13000 cell centres land on concept-01 grass; 4848 of the 5065 current buildable cells (95.7%) are on grass; 217 buildable cells (4.3%) are off-grass and 216 grass cells (4.3%) are not buildable; 4871 cells are fully inside (4 corners).** Polygon raster: 94.5% of polygon inside grass, 95.3% of grass covered; boundary dist median 0-3.6 px, p90 ~18.7 px (1.3 cell widths = 0.37 world), max 92 px.
  - Buildable off-grass (blue): upper-right cliff/rock foot 77+16 cells; top apex cliff foot 52+18; upper-left spur 17+4; left cliff foot 11+5; right-lower foot 13; plus polygon overlap on the lower-left sand edge (~56 cells, c01 539..718 x 813..900).
  - Grass not buildable (orange): right-side grass pocket **108 cells** (c01 1053..1161 x 519..605); lower-right coast strips 39+34; upper-left cliff-foot strip 21; left-corner tip 12.
  - Lattice efficiency: 5064 centre-in vs 5292 area-equiv = **95.7%** (cells are small: 14.4 x 7.2 c01 px).

### Corrections for plans A / B / C (`concept01_plans_overlay.png`)

- **Plan A — keep island + 2:1 grid**: replace `MyBuildableArea.points` with `concept01_grass_polygon.json` `polygon_simplified_world` (60 pts, 105.8 world^2). With current gridOrigin: 5064 centre-in / 4871 full-in. Optionally shift gridOrigin by (-0.50, -0.11) cells -> **(-4.10, -12.422)**: 5106 centre-in / 4894 full-in. Valid cells on grass rises 4848 -> 5064-5106 (+4.5..5.3%). Optional: GridProjection.localScale.y 0.5 -> 0.60/0.65 lifts centre-in efficiency to 99.4/100% (lattice edges match meadow slopes) but enlarges cell world area +20..30% (same growth for footprints); rotation 45 -> 35..40 deg gives 5156..5269 centre-in but breaks isometric alignment. Recommendation: keep negative geometry, change polygon + small origin shift only.
- **Plan B — keep outer silhouette, lower cliff intrusion**: grass + cliff-foot band inside 01 land: d = 25 px (**0.49 world**): area 130.4 world^2 (+22.5%), **5941 cells** centre-in / 5760 full-in; d = 40 px (0.79 world): 143.4 world^2, 6405 / 6212; d = 50 px (0.99 world): 151.6 world^2, 6668 / 6492; d = 75 px (1.48 world): 170.0 world^2, 7286 / 7097. Suggested B25 polygon = 52 pts (world bbox x -5.33..13.08, y -6.13..7.40), B50 = 50 pts (x -5.83..13.18, y -6.63..7.89), both in JSON. Recommended: **B25** (repaint cliff bases ~2.5 cells; cliff tops/silhouette unchanged).
- **Plan C — local coast + cliff edits**: B25 + all land that concept 02 adds over 01 (east/south reclamation incl. harbor/dock, 27.9 world^2) = **160.5 world^2, 6806 cells** centre-in / 6602 full (92-pt polygon, world bbox x -5.33..15.36, y -8.49..7.39). Grass + 02 reclamation without cliff strip would be ~134.3 world^2 (~6715 cell-equiv). Recommended only if targeting 02-level density with harbor.

## 5. On-screen metrics at 1920x1080

World -> px scale = 1080/(2*ortho). Cell diamond 0.282843 x 0.141421 world; 4x4 footprint diamond 1.13137 x 0.565685 world; 1200 px sprite at PPU100 / scale 0.2 = 2.4 world tall (900 px visual = 1.8 world; **visual height = 3.18x the 4x4 footprint diamond height**, 1.59x its width). Constant across zooms.

| ortho | px/world | 1 cell px (w x h) | 4x4 diamond px (w x h) | 6x6 diamond px | 8x8 diamond px | 900px visual px | island_hand px |
|---|---|---|---|---|---|---|---|
| 2.5 | 216.0 | 61.1 x 30.5 | 244.4 x 122.2 | 366.6 x 183.3 | 488.8 x 244.4 | 388.8 | 5914 x 5119 |
| 3.75 | 144.0 | 40.7 x 20.4 | 162.9 x 81.5 | 244.4 x 122.2 | 325.8 x 162.9 | 259.2 | 3943 x 3413 |
| 4.4 | 122.7 | 34.7 x 17.4 | 138.9 x 69.4 | 208.3 x 104.1 | 277.7 x 138.9 | 220.9 | 3360 x 2909 |
| 10.0 | 54.0 | 15.3 x 7.6 | 61.1 x 30.5 | 91.6 x 45.8 | 122.2 x 61.1 | 97.2 | 1479 x 1280 |
| 12.0 | 45.0 | 12.7 x 6.4 | 50.9 x 25.5 | 76.4 x 38.2 | 101.8 x 50.9 | 81.0 | 1232 x 1066 |
| 15.0 | 36.0 | 10.2 x 5.1 | 40.7 x 20.4 | 61.1 x 30.5 | 81.5 x 40.7 | 64.8 | 986 x 853 |
- Full-island zoom: island_hand 27.38 x 23.70 world -> fits 1920x1080 at ortho >= **11.85** (vertical) / >= 7.70 (horizontal); at ortho 12 the island is 1232 x 1066 px; ortho 10 crops 200 px vertically; ortho 15 -> 986 x 853 px. Camera maxZoomSize 20.

Buildings that fit inside the buildable region at 45% / 60% coverage (floor(cells * coverage / w^2)):

| buildable region (cells) | 4x4 @45%/60% | 6x6 @45%/60% | 8x8 @45%/60% |
|---|---|---|---|
| Current buildable cells (5065) | 142/189 | 63/84 | 35/47 |
| Plan A: concept-01 grass, current gridOrigin (5064) | 142/189 | 63/84 | 35/47 |
| Plan A: concept-01 grass, best gridOrigin (-4.10,-12.422) (5106) | 143/191 | 63/85 | 35/47 |
| Plan B25: grass + 0.49 world cliff-foot strip (5941) | 167/222 | 74/99 | 41/55 |
| Plan B50: grass + 0.99 world cliff-foot strip (6668) | 187/250 | 83/111 | 46/62 |
| Plan C: B25 + concept-02 added land (6806) | 191/255 | 85/113 | 47/63 |
- Targets vs current 5065 cells: 40/60/80 buildings of 4x4 use 12.6 / 19.0 / 25.3% of cells (fits both 45% and 60% coverage comfortably); 6x6 uses 28.4 / 42.6 / 56.9% (60 buildings ~ 45% ceiling, 80 ~ 60% ceiling); 8x8 uses 50.5 / 75.8 / 101.1% (40 already exceeds 45% coverage; 60-80 impossible). 80-building towns need mostly 4x4 footprints or Plan B50/C.

## Caveats
- Grass mask = HSV (hue 28..43, S>=60, V>=110) inside land mask + morphology; includes flowers/highlights and tiny grass pockets, excludes bushes (hue 44..60) and sand.
- Registration is a global similarity fit to land masks; p90 boundary error ~0.26 world is repaint variance, not fit error.
- No tracked files, assets, git state, Unity or ComfyUI processes were touched. Intermediate `_gg_*` / `_hand_*` files are my scratch outputs only.
