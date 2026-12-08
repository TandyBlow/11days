# R42 P3 — remaining buildings: solid structures and measurements

Status: **ten 4x4 structures and four props built as solid models, rendered and measured.** All
ten structures pass the numeric acceptance; the renders use the model's faceted materials, not a
new watercolor pass. Art quality is for user/external review; no art pass is claimed. No old 2D
asset is presented as a new asset.

## Solid structures

Built from the prefab sprites, **not** from the R38 plane plans:

- Specs: `Tools/r42_p3_specs.py`; builder: `Tools/blender_r42_p3_solid.py`.
- Camera: orthographic, azimuth 45 deg, elevation 30 deg (`RotX60 / RotZ45`), 500 px/world,
  640x752 transparent canvas. Content bbox centered and bottom-aligned; the footprint itself is
  centered on the world origin.
- A four-sided base slab carries the full BuildingData footprint; walls, roofs, doors, windows,
  awnings, counters and props are separate solid parts. The camera sees the `+x` and `-y` faces,
  so all doors/windows are placed there.
- Passes per building: `block.png` (flat colour), `render.png` (sun + faceted colour),
  `sil.png`, `depth.png`, `camera.json`; `line.png` and `edges.png` from the metric pass.
- The ten 4x4 footprints project to **565.69 px**. All ten measure **0.00 px** center error,
  **0.00 deg** horizontal error, **0.00 deg** vertical error: `pass=true` in each
  `metrics.json`, summarized in `solid_status.json`.
- Props: `Road_01` 2x2 -> 282.84 px; `Decoration_01` 2x2 -> 282.84 px; `Decoration_02` and
  `Decoration_03` 8x8 -> 1131.37 px. All pass the same axis/anchor checks; they are props, not
  building designs.

| Building | Floors / roof | Preserved details | Metric |
| -- | -- | -- | -- |
| Resident_03 | 1 + gable slate | stone body, front-gable door, two windows, gable window, chimney, step | pass |
| Resident_04 | 3-level stone tower, flat parapet | plinth, crenellations, arched-position door/windows, balcony | pass |
| Resident_05 | courtyard ring, four hip tile roofs | central sunken court/pool, front and right doors, windows, planters | pass |
| Resident_06 | 2.5 + hip tile roof | mansion massing, three window rows, balcony, porch, chimney (sprite `Resident_07_final.png`) | pass |
| Commercial_01 | 1 + green hip roof | yellow walls, green base, awning/sign, shopfront, counter, crates/produce | pass |
| Commercial_02 | open thatch stall | four posts, back wall, counter, barrels, goods, side window | pass |
| Commercial_03 | 1.5 + thatch gable | stone lower floor, timber/cream upper, porch, upper windows, barrels | pass |
| Commercial_05 | low pottery stall | four posts, low back wall, tile hip roof, six pots, table | pass |
| Commercial_06 | 2 + thatch gable | stone lower/timber upper, balcony, blue awning, barrels/plant | pass |
| FarmLand_01 | tilled plot | raised wooden border, six rows of sprouts | pass (`kind=ground`) |

The four previously modelled buildings are the new P2 sprites, shown as `[P2]` in
`lineup.png`; the ten new structures are `[P3]`. `solid_sheet.png` is original | solid render
per building. `lineup.png` is the unified 18-entry BuildingDatabase display.

## R38 plan audit (source rejected)

The ten R38 plans were rendered and measured before the solid rebuild; they are flat plane
decompositions, not solids:

| Building | Plan | Planes | Numeric | Why it was not reused |
| -- | -- | -- | -- | -- |
| Resident_03 | r03 | 7 | pass | no door/window planes; one roof slope |
| Resident_04 | r04_v3 | 12 | pass | flat awning on posts, not the tower |
| Resident_05 | r05_v2 | 9 | pass | no door/window/floor geometry |
| Resident_06 | r06_v2 | 5 | fail | half-scale gable wall |
| Commercial_01 | rshop1 | 9 | pass | canopy, not the corner shop |
| Commercial_02 | rshop2 | 7 | fail | oversized roof plane |
| Commercial_03 | rshop3 | 3 | fail | roof tiles only |
| Commercial_05 | rshop5 | 2 | fail | display/ground plane |
| Commercial_06 | rshop6_v3 | 9 | pass | three-storey house, not the pottery stall |
| FarmLand_01 | farm | 1 | fail | horizontal field only |

The plan-to-building mapping was assumed from filename order; the mismatches were visible in
`structure_sheet.png`. The plans were not used for the solid models.

## AI candidates (rejected)

Two candidates, both recorded with workflow, raw PNG, verdict and comparison:

| Candidate | Settings | Result |
| -- | -- | -- |
| `ai_r03/c0e8f19c_000.png` | img2img from the block, denoise 0.75, depth 0.85 + silhouette 0.35 + lineart 0.75, IPAdapter 0.4 (`struct.json`) | follows the plan at IoU 0.981, but a flat two-tone paper cutout: no stone/tile texture, no doors/windows, opaque brown background |
| `ai_r03/empty/2323bab2_000.png` | empty latent, denoise 1.0, depth 0.85 + silhouette 0.70 + lineart 0.75, IPAdapter 0.4 (documented R38 trial-4 configuration) | flat blue graphic over the plan; no door/window/stone/tile detail; opaque cream background |

Both failed because the input was a zero-thickness plane assembly. The solid rebuild is the
response: the current `render.png` files use the model's faceted materials, the allowed fallback
when AI output distorts or fails. Neither AI image is stretched or used as an asset.
`ArtSource/R38Workflows/r38_wf4.json` is absent from this repository; the available workflows are
`struct.json`, `normal.json`, `repair.json`.

## Reproduce

```bat
blender.exe -b --python Tools\blender_r42_p3_solid.py -- all
D:\software\Anaconda\python.exe Tools\r42_p3_metrics.py ArtSource\R42Structures\Resident_03
D:\software\Anaconda\python.exe Tools\r42_p3_solid_sheet.py
```

The builder writes all fourteen directories under `ArtSource\R42Structures\<name>`; the metric
pass can be rerun per directory. The AI job needs the four structure images and the original
sprite uploaded under the names in `ai_r03/empty/workflow.json`.

## Review / next

- The faceted renders preserve the massing, floor count, roof type, door/window placement, use
  and main colour; they are not final watercolor art.
- Unity integration of the ten structures and the final material pass are deferred to review;
  no official rendering has been replaced.
- `C:\ArtSource\R42Structures\Resident_03` was accidentally written by Blender earlier because
  a relative render path resolved against the unsaved blend directory. The files were copied
  into the repo, the script now writes absolute paths, and the outside copy is left for the user
  to delete.
