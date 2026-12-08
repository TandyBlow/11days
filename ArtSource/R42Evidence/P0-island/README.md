# R42 P0 — island restoration evidence

Branch `experiment/r42-art-recovery`, based on `784db15` (R41 HEAD).
Baseline `f98ac32` (R34, island look reference), cliff repaint `1025bfc` (R37).

## Actual sprite reference

`SampleScene.unity` island `SpriteRenderer` uses guid `bc02cc7d74eac8a442d10a1e68604002`,
which is `Assets/Resources/IslandR21/island_hand.png`.

- `Assets/Sprites/island_draw_1.png` exists but its guid is not referenced by the scene; it is identical to R34.
- `Assets/Sprites/island_final_final.png` does not exist in R34 or current `Assets/`. Only source backups remain:
  `ArtSource/Backup/island_final_final.original.png`, `.pre_ground_detail.png`, `iso45_ground/island_final_final.png`.
  The R21 pipeline (`Tools/gen_island_r21.py` -> `Tools/process_island_r21.py`) used that source to produce `island_hand.png`.

## Verification (decoded RGBA)

`Tools/verify_island_r42.py` -> `island_verify.json`.

| Check | Result |
| -- | -- |
| Island size | 2738 x 2370 |
| Alpha identical R34 vs current | yes |
| Changed pixels | 34,899 |
| Changed bbox | x 464..966, y 744..1462 |
| R37 ROI `(427,744,540,760)` | 34,899 changed inside, **0 outside** |
| `SampleScene.unity` identical to R34 | yes |
| `BuildManager` / `GridSystem` / `BuildableArea` identical to R34 | yes |
| `island_draw_1.png`, `island_sample_3.png` identical to R34 | yes |
| 16 road sprites `Assets/Resources/Ground/Road/road_00..15.png` identical to R34 | yes |

R41 `285edf7` had replaced all 16 road sprites; they were restored from the R34 worktree.
The R41 night island tint in `DayLighting.ApplyGround` was restored to the R34 value.

## Runtime state (empty-island capture)

`restored_state.txt` records: sprite `island_hand`, material `Sprites-Default`, PPU 100,
transform `(2.92, 0.69)`, bounds `13.69 x 11.85`, `R41Route.Enabled=False`,
no `[IslandGroundR41]`, no `[R41ContactRoots]`, isolated save path.

## Captures

Same camera `(2.92,0.69,-10)`, orthographic size 12.5, 1920x1080, day progress 0.25,
HUD / buildings / residents hidden.

- `restored_day_025.png` — current branch (R37 cliff kept, R34 roads).
- `r34_day_025.png` — R34 worktree build (separate `Builds/Windows_R34_P0`).
- `compare_side_by_side.png`, `cliff_roi_compare_x2.png`, `diff_land_amplified_x8.png`,
  `diff_full_amplified_x8.png`.
- `shot_compare.json` — diff stats cropped to the island alpha.

Land diff (509,779 island pixels, 1920x1080): mean 1.92/255, p95 7, p99 13.
5,760 px differ by >8 inside the projected R37 ROI; 8,440 px >8 outside it,
but only **2 px >32 outside the ROI** and 1 px outside ROI+100
(`(1126,591)`, delta 39, a flower/lantern antialias pixel). No colour block,
texture block or outline shift outside the cliff. Water diff (mean 10.3) is
wave/foam animation and is excluded by the island alpha mask.
The low-level dots across the grass are R42's softened prop shadows and
cloud-shadow drift, both present in the "known non-P0 differences" list.

The public Google Drive reference image could not be fetched (Google sign-in HTML, no anonymous access);
the R34 build capture is used as the baseline instead.

## Reproduce

R34 baseline build (the worktree must resolve its local Locus package or drop it from `Packages/manifest.json`):

```bat
git worktree add --detach _simshots/r34_worktree f98ac32
copy ArtSource\R42Evidence\P0-island\capture\R42IslandCapture.cs _simshots\r34_worktree\Assets\Scripts\
copy ArtSource\R42Evidence\P0-island\capture\R42BuildP0.cs _simshots\r34_worktree\Assets\Editor\
"D:\software\Unity\2022.3.27f1c1\Editor\Unity.exe" -batchmode -quit ^
  -projectPath _simshots\r34_worktree -executeMethod R42BuildP0.Build ^
  -logFile _simshots\r34_worktree\Builds\r34_p0_build.log
```

Run the baseline player (isolated save, 1920x1080, then it quits):

```bat
cd _simshots\r34_worktree\Builds\Windows_R34_P0
第十一日.exe -shot D:\others\TapTapGameJam\11days_2\ArtSource\R42Evidence\P0-island\r34_dummy.png ^
  -shotdelay 120 -r42island D:\others\TapTapGameJam\11days_2\ArtSource\R42Evidence\P0-island ^
  -screen-width 1920 -screen-height 1080 -screen-fullscreen 0 ^
  -logFile D:\others\TapTapGameJam\11days_2\ArtSource\R42Evidence\P0-island\r34_player.log
```

Restored capture: Play Mode on `SampleScene`, camera `(2.92,0.69,-10)`, ortho 12.5,
`DayLighting.ProgressOverride=0.25`, `UIManager.HideInGameUI()`, all `BuildingInstance`
disabled, then `ScreenCapture.CaptureScreenshot("_simshots/r42_p0/restored_day_025.png")`.
`restored_state.txt` is written by the same snippet. Real save SHA-256 before/after:
`real_save_before.sha256` / unchanged `c15e99d1…`.

Compare:

```bat
D:\software\Anaconda\python.exe Tools\verify_island_r42.py
D:\software\Anaconda\python.exe Tools\compare_island_shots_r42.py
```

## Known non-P0 differences

- R42 soft shadows (`GroundShadow` prop alpha, `Day1CelSprite` baked-shadow alpha) were kept.
- R37 added 7 rocks and 2 bushes in `IslandScenery`; kept by instruction.
- Cloud shadows and shore foam use wall-clock phases; diff statistics are clipped to the island alpha and water is reported separately.
