# R42 P3 — remaining buildings: inventory and structural pilot

Status: **inventory complete, all ten remaining structure plans rendered and measured, one AI
candidate rejected; correct per-building geometry is still missing.** No old 2D asset is being
presented as a new asset, and no art pass is claimed.

## Actual BuildingDatabase inventory

`Assets/Resources/BuildingDatabase.asset` contains 18 entries. Four already have R42 offline
sprites:

- 平房 `Resident_01`, 高脚屋 `Resident_02`, 鱼店 `Commercial_04`, 瞭望塔 `Decoration_04`.

The other 14 entries:

| Asset | Name | Footprint | Type | Kind |
| -- | -- | -- | -- | -- |
| `Resident_03` | 石头房 | 4x4 | Residential | structure |
| `Resident_04` | 塔楼 | 4x4 | Residential | structure |
| `Resident_05` | 合院 | 4x4 | Residential | structure |
| `Resident_06` | 大豪斯 | 4x4 | Residential | structure |
| `Commercial_01` | 路边摊 | 4x4 | Commercial | structure |
| `Commercial_02` | 小店 | 4x4 | Commercial | structure |
| `Commercial_03` | 中店 | 4x4 | Commercial | structure |
| `Commercial_05` | 陶瓷店 | 4x4 | Commercial | structure |
| `Commercial_06` | 大店 | 4x4 | Commercial | structure |
| `FarmLand_01` | 农田 | 4x4 | Farmland | ground field |
| `Road_01` | 路 | 2x2 | Road | prop |
| `Decoration_01` | 树 | 2x2 | Decoration | prop |
| `Decoration_02` | 喷泉 | 8x8 | Decoration | landmark |
| `Decoration_03` | 海洋之心 | 8x8 | Decoration | NG+ landmark |

Full machine-readable inventory: `inventory.json` (database order, prefab/sprite paths,
anchors). `Commercial_07..10`, `House_Data` and `Resident_07..10` exist as data assets but have no
prefab and no sprite, so they are not part of the 18-entry database.

## R38 plans audit

The R38 plane decompositions exist for the ten 4x4 structures. They are **flat plane
decompositions of the 2D sprites**, not complete 3D structures:

| Plan | Planes | What is present | Gap |
| -- | -- | -- | -- |
| `r03_plan.json` | 7 | two walls, one roof plane, two chimneys, step | no door/window planes; roof is one slope, not the original gable/tile stack |
| `r04_plan_v3.json` | 12 | counter, awning, shelf | shop-like; mapping to 塔楼 is unverified |
| `r05_plan_v2.json` | 9 | courtyard walls and four roof planes | no floor/door/window geometry |
| `r06_plan_v2.json` | 5 | walls, terrace, two roof planes | no door/window/floor split |
| `rshop1_plan.json` | 9 | walls, roof, cart/crates | no storefront detail |
| `rshop2_plan.json` | 7 | ground and roof planes | no walls/doors |
| `rshop3_plan.json` | 3 | roof tiles only | no walls or ground |
| `rshop5_plan.json` | 2 | display/ground planes | not usable as a structure |
| `rshop6_v3_plan.json` | 9 | walls, gable, roof | no door/window/floor split |
| `farm_plan.json` | 1 | ground field | not a building |

The brief's `ArtSource/R38Workflows/r38_wf4.json` is not present in this repository. The
available verified workflows are `struct.json`, `normal.json` and `repair.json`; `struct.json`
uses SDXL + union depth/segment/lineart ControlNet + IPAdapter.

## Ten structure blocks

Every remaining 4x4 plan was rendered with the same camera and measured; see
`structure_sheet.png` for the original sprite next to each block and `structure_status.json` for
the numbers. `ArtSource/R42Structures/<name>/` holds `block.png`, `sil.png`, `depth.png`,
`line.png`, `edges.png`, `camera.json`, `metrics.json`.

| Building | Plan | Planes | Base px | Base err | Center err | Numeric | Semantic |
| -- | -- | -- | -- | -- | -- | -- | -- |
| Resident_03 | r03 | 7 | 565.69 | 0.00% | 0.00 | pass | house form, but one roof slope and no door/windows |
| Resident_04 | r04_v3 | 12 | 565.69 | 0.00% | 0.00 | pass | **wrong**: flat awning on posts, not the tower |
| Resident_05 | r05_v2 | 9 | 565.69 | 0.00% | 0.00 | pass | plausible courtyard volume, no door/window/floor detail |
| Resident_06 | r06_v2 | 5 | 282.84 | 50.00% | 135.9 | fail | half-scale gable wall, not the two-storey mansion |
| Commercial_01 | rshop1 | 9 | 565.69 | 0.00% | 0.00 | pass | **wrong**: canopy, not the corner shop |
| Commercial_02 | rshop2 | 7 | 325.59 | 42.44% | 80.3 | fail | oversized roof plane |
| Commercial_03 | rshop3 | 3 | 1113.94 | 96.92% | 306.6 | fail | roof tiles only |
| Commercial_05 | rshop5 | 2 | 361.60 | 36.08% | 127.0 | fail | display/ground plane |
| Commercial_06 | rshop6_v3 | 9 | 565.69 | 0.00% | 0.00 | pass | **wrong**: three-storey house, not the pottery stall |
| FarmLand_01 | farm | 1 | 565.69 | 0.00% | 0.00 | fail | horizontal field only; no vertical edges |

The plan-to-building mapping is assumed from the R38 filename order (r03→Resident_03,
r04→Resident_04, …); there is no explicit manifest. The mismatches below are visible in
`structure_sheet.png` regardless of the mapping.

The four numeric passes are not four usable assets. Resident_04, Commercial_01 and Commercial_06
follow their plan's silhouette but the plan does not depict the building in the database; they
are exactly the "old or wrong asset passed off as new" case the brief forbids. Resident_05 is the
only other plausible volume, and it still lacks door/window/floor geometry.

## AI candidates for Resident_03

Two candidates, both rejected, both recorded with their workflow, raw PNG, verdict and
original | block | AI comparison:

| Candidate | Settings | Result |
| -- | -- | -- |
| `ai_r03/c0e8f19c_000.png` | img2img from the block, denoise 0.75, depth 0.85 + silhouette 0.35 + lineart 0.75, IPAdapter 0.4 (`struct.json`) | follows the plan at IoU **0.981**, but reads as a flat two-tone paper cutout: no stone/wood/tile texture, no doors or windows, opaque brown background |
| `ai_r03/empty/2323bab2_000.png` | empty latent, denoise 1.0, depth 0.85 + silhouette 0.70 + lineart 0.75, IPAdapter 0.4 (the documented R38 trial-4 configuration) | a flat blue graphic painted over the plan; no door, window, stone or tile detail; opaque cream background |

Both attempts show the same limit: the input is a **zero-thickness plane assembly**, so the
model paints the planes instead of reconstructing a building. The second run is not a parameter
tune for a better picture; it checks the documented adopted R38 configuration after the img2img
failure. Neither output is stretched, and neither is used as an asset.

## Resident_03 pilot

`ArtSource/R42Structures/Resident_03/metrics.json`: 8 horizontal edges, max error **0.00°**
(limit 2°); 7 vertical edges, max error **0.00°** (limit 1°); base width **565.69 px**, error
**0.00%** (limit 2%); footprint center to grid center **0.00 px** (limit 2 px). The numeric
framework works; the plan it measured is incomplete.

## Reproduce

```bat
blender.exe -b --python Tools\blender_r42_p3_struct.py -- ^
  ArtSource\R38Plane\r03_plan.json Resident_03 ArtSource\R42Structures\Resident_03
D:\software\Anaconda\python.exe Tools\r42_p3_metrics.py ArtSource\R42Structures\Resident_03
D:\software\Anaconda\python.exe Tools\r42_p3_sheet.py
```

The AI job needs the four structure images and `Resident_03_final.png` uploaded to ComfyUI under
the names in `ai_r03/empty/workflow.json`; the workflow is validated and free.

## Blocker / next

The R38 plans cannot supply P3. Three numerically valid plans depict the wrong building and two
more are incomplete; the rest fail the footprint itself. Correct per-building geometry has to be
authored from the original sprites before any texture work:

1. Build 3D geometry per building with the R40 box/beam method, preserving floor count, roof
   type, door/window positions, use and main colour.
2. Re-run `Tools/blender_r42_p3_struct.py` + `Tools/r42_p3_metrics.py` on each new plan.
3. Texture only after the structure passes; use `ArtSource/R38Workflows/struct.json`
   (depth+segment+lineart + IPAdapter) with the original sprite as reference. The two r03
   attempts show both img2img and empty-latent modes paint a flat plane assembly instead of a
   building; reject drift instead of stretching.
4. Produce the unified 14-building lineup from the new assets.

No P3 render is integrated into the game.

`C:\ArtSource\R42Structures\Resident_03` was accidentally written by Blender because a relative
render path resolves against the unsaved blend directory. The files were copied into the repo;
the script now writes absolute paths. The outside copy is left for the user to delete.
